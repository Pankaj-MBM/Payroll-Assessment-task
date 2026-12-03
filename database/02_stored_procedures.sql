-- Stored procedures used by the API
--
-- Custom error numbers (API converts them to status codes):
--   51001 invalid month/year       -> 400
--   51002 future month             -> 400
--   51003 payroll already run      -> 409
--   51004 attendance missing       -> 422
--   51005 no employees to pay      -> 422
--   51010 edit/delete of a finalised run (from triggers)

SET NOCOUNT ON;
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetEmployees
AS
BEGIN
    SET NOCOUNT ON;

    SELECT e.EmployeeId,
           e.EmployeeCode,
           e.FullName AS Name,
           d.Name AS Department,
           e.BasicSalary,
           e.DateOfJoining,
           e.DateOfLeaving,
           CAST(CASE WHEN e.DateOfLeaving IS NULL OR e.DateOfLeaving >= CAST(GETDATE() AS DATE)
                     THEN 1 ELSE 0 END AS BIT) AS IsActive
    FROM dbo.Employees e
    JOIN dbo.Departments d ON d.DepartmentId = e.DepartmentId
    ORDER BY e.EmployeeCode;
END;
GO

-- Employees who worked at least one day in the month, with their attendance
-- (WorkingDays / DaysPresent come back NULL if attendance is not entered)
CREATE OR ALTER PROCEDURE dbo.usp_GetEmployeeAttendance
    @Month INT,
    @Year  INT
AS
BEGIN
    SET NOCOUNT ON;

    IF @Month IS NULL OR @Month NOT BETWEEN 1 AND 12 OR @Year IS NULL OR @Year NOT BETWEEN 2000 AND 2100
        THROW 51001, N'Month must be 1-12 and year must be 2000-2100.', 1;

    DECLARE @StartDate DATE = DATEFROMPARTS(@Year, @Month, 1);
    DECLARE @EndDate DATE = EOMONTH(@StartDate);

    SELECT e.EmployeeId,
           e.EmployeeCode,
           e.FullName AS Name,
           d.Name AS Department,
           e.BasicSalary,
           a.WorkingDays,
           a.DaysPresent
    FROM dbo.Employees e
    JOIN dbo.Departments d ON d.DepartmentId = e.DepartmentId
    LEFT JOIN dbo.Attendance a ON a.EmployeeId = e.EmployeeId AND a.[Year] = @Year AND a.[Month] = @Month
    WHERE e.DateOfJoining <= @EndDate
      AND (e.DateOfLeaving IS NULL OR e.DateOfLeaving >= @StartDate)
    ORDER BY e.EmployeeId;
END;
GO

-- Calculates and saves the payroll for a month.
--   Gross = Basic / WorkingDays * DaysPresent   (rounded to rupee)
--   PF    = 12% of Basic                        (rounded, max = Gross)
--   PT    = 200                                 (max = what is left after PF)
--   Net   = Gross - PF - PT
-- Same logic as PayrollCalculator.cs (there is an integration test comparing both).
CREATE OR ALTER PROCEDURE dbo.usp_RunPayroll
    @Month INT,
    @Year  INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Month IS NULL OR @Month NOT BETWEEN 1 AND 12 OR @Year IS NULL OR @Year NOT BETWEEN 2000 AND 2100
        THROW 51001, N'Month must be 1-12 and year must be 2000-2100.', 1;

    DECLARE @StartDate DATE = DATEFROMPARTS(@Year, @Month, 1);
    DECLARE @EndDate DATE = EOMONTH(@StartDate);

    IF @StartDate > CAST(GETDATE() AS DATE)
        THROW 51002, N'Payroll cannot be run for a future month.', 1;

    DECLARE @PFRate DECIMAL(5, 4) = 0.12;
    DECLARE @ProfessionalTax DECIMAL(18, 2) = 200;
    DECLARE @PayrollRunId INT;
    DECLARE @ErrorMessage NVARCHAR(2048);

    DECLARE @Items TABLE
    (
        EmployeeId      INT PRIMARY KEY,
        EmployeeCode    VARCHAR(20),
        EmployeeName    NVARCHAR(150),
        DepartmentName  NVARCHAR(100),
        BasicSalary     DECIMAL(18, 2),
        WorkingDays     TINYINT NULL,
        DaysPresent     TINYINT NULL,
        GrossPay        DECIMAL(18, 2) NULL,
        PFDeduction     DECIMAL(18, 2) NULL,
        ProfessionalTax DECIMAL(18, 2) NULL
    );

    BEGIN TRY
        BEGIN TRANSACTION;

        -- UPDLOCK + HOLDLOCK: if two users run the same month together,
        -- the second one waits here and then gets the "already run" error
        IF EXISTS (SELECT 1 FROM dbo.PayrollRuns WITH (UPDLOCK, HOLDLOCK)
                   WHERE [Year] = @Year AND [Month] = @Month)
            THROW 51003, N'Payroll has already been run for this month.', 1;

        INSERT INTO @Items (EmployeeId, EmployeeCode, EmployeeName, DepartmentName, BasicSalary,
                            WorkingDays, DaysPresent, GrossPay, PFDeduction, ProfessionalTax)
        SELECT e.EmployeeId, e.EmployeeCode, e.FullName, d.Name, e.BasicSalary,
               a.WorkingDays, a.DaysPresent,
               calc.GrossPay, pf.PFDeduction, pt.ProfessionalTax
        FROM dbo.Employees e
        JOIN dbo.Departments d ON d.DepartmentId = e.DepartmentId
        LEFT JOIN dbo.Attendance a ON a.EmployeeId = e.EmployeeId AND a.[Year] = @Year AND a.[Month] = @Month
        CROSS APPLY (SELECT ROUND(e.BasicSalary * a.DaysPresent / a.WorkingDays, 0) AS GrossPay,
                            ROUND(e.BasicSalary * @PFRate, 0) AS FullPF) calc
        CROSS APPLY (SELECT CASE WHEN calc.FullPF < calc.GrossPay THEN calc.FullPF
                                 ELSE calc.GrossPay END AS PFDeduction) pf
        CROSS APPLY (SELECT CASE WHEN @ProfessionalTax < calc.GrossPay - pf.PFDeduction THEN @ProfessionalTax
                                 ELSE calc.GrossPay - pf.PFDeduction END AS ProfessionalTax) pt
        WHERE e.DateOfJoining <= @EndDate
          AND (e.DateOfLeaving IS NULL OR e.DateOfLeaving >= @StartDate);

        IF NOT EXISTS (SELECT 1 FROM @Items)
            THROW 51005, N'No employees were working in this month.', 1;

        -- don't pay anyone 0 just because their attendance was not entered
        IF EXISTS (SELECT 1 FROM @Items WHERE WorkingDays IS NULL)
        BEGIN
            SELECT @ErrorMessage = N'Attendance is missing for: '
                + STRING_AGG(CONCAT(EmployeeCode, N' ', EmployeeName), N', ') WITHIN GROUP (ORDER BY EmployeeCode)
            FROM @Items
            WHERE WorkingDays IS NULL;

            THROW 51004, @ErrorMessage, 1;
        END;

        INSERT INTO dbo.PayrollRuns ([Year], [Month], EmployeeCount, TotalGrossPay, TotalPFDeduction,
                                     TotalProfessionalTax, TotalNetPay)
        SELECT @Year, @Month, COUNT(*), SUM(GrossPay), SUM(PFDeduction), SUM(ProfessionalTax),
               SUM(GrossPay - PFDeduction - ProfessionalTax)
        FROM @Items;

        SET @PayrollRunId = SCOPE_IDENTITY();

        INSERT INTO dbo.PayrollRunItems (PayrollRunId, EmployeeId, EmployeeCode, EmployeeName, DepartmentName,
                                         BasicSalary, WorkingDays, DaysPresent, GrossPay, PFDeduction,
                                         ProfessionalTax, NetPay)
        SELECT @PayrollRunId, EmployeeId, EmployeeCode, EmployeeName, DepartmentName,
               BasicSalary, WorkingDays, DaysPresent, GrossPay, PFDeduction,
               ProfessionalTax, GrossPay - PFDeduction - ProfessionalTax
        FROM @Items;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;
        THROW;
    END CATCH;

    -- 1) run summary  2) payroll lines
    SELECT PayrollRunId, [Month], [Year], EmployeeCount, TotalGrossPay, TotalPFDeduction,
           TotalProfessionalTax, TotalNetPay, TODATETIMEOFFSET(FinalisedAt, 0) AS FinalisedAt
    FROM dbo.PayrollRuns
    WHERE PayrollRunId = @PayrollRunId;

    SELECT EmployeeId, EmployeeCode, EmployeeName AS Name, DepartmentName AS Department,
           BasicSalary, WorkingDays, DaysPresent, GrossPay, PFDeduction, ProfessionalTax, NetPay
    FROM dbo.PayrollRunItems
    WHERE PayrollRunId = @PayrollRunId
    ORDER BY EmployeeId;
END;
GO

-- Saved payroll for a month with paging.
-- Returns 1) run summary (no row if not run yet)  2) one page of lines
CREATE OR ALTER PROCEDURE dbo.usp_GetPayrollRun
    @Month      INT,
    @Year       INT,
    @PageNumber INT = 1,
    @PageSize   INT = 50
AS
BEGIN
    SET NOCOUNT ON;

    IF @PageNumber < 1 SET @PageNumber = 1;
    IF @PageSize NOT BETWEEN 1 AND 500 SET @PageSize = 50;

    DECLARE @PayrollRunId INT = (SELECT PayrollRunId FROM dbo.PayrollRuns
                                 WHERE [Year] = @Year AND [Month] = @Month);

    SELECT PayrollRunId, [Month], [Year], EmployeeCount, TotalGrossPay, TotalPFDeduction,
           TotalProfessionalTax, TotalNetPay, TODATETIMEOFFSET(FinalisedAt, 0) AS FinalisedAt
    FROM dbo.PayrollRuns
    WHERE PayrollRunId = @PayrollRunId;

    SELECT EmployeeId, EmployeeCode, EmployeeName AS Name, DepartmentName AS Department,
           BasicSalary, WorkingDays, DaysPresent, GrossPay, PFDeduction, ProfessionalTax, NetPay
    FROM dbo.PayrollRunItems
    WHERE PayrollRunId = @PayrollRunId
    ORDER BY EmployeeId
    OFFSET (@PageNumber - 1) * @PageSize ROWS
    FETCH NEXT @PageSize ROWS ONLY;
END;
GO

CREATE OR ALTER PROCEDURE dbo.usp_GetPayslip
    @PayrollRunId INT,
    @EmployeeId   INT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT r.PayrollRunId, r.[Month], r.[Year], TODATETIMEOFFSET(r.FinalisedAt, 0) AS FinalisedAt,
           i.EmployeeId, i.EmployeeCode, i.EmployeeName AS Name, i.DepartmentName AS Department,
           i.BasicSalary, i.WorkingDays, i.DaysPresent, i.GrossPay, i.PFDeduction,
           i.ProfessionalTax, i.NetPay
    FROM dbo.PayrollRunItems i
    JOIN dbo.PayrollRuns r ON r.PayrollRunId = i.PayrollRunId
    WHERE i.PayrollRunId = @PayrollRunId
      AND i.EmployeeId = @EmployeeId;
END;
GO
