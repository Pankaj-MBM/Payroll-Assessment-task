-- Payroll database schema
-- Script can be run again safely, tables are created only if they don't exist.

SET NOCOUNT ON;
GO

IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Departments
    (
        DepartmentId INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Departments PRIMARY KEY,
        Name         NVARCHAR(100) NOT NULL,
        CreatedAt    DATETIME2(0) NOT NULL CONSTRAINT DF_Departments_CreatedAt DEFAULT SYSUTCDATETIME(),

        CONSTRAINT UQ_Departments_Name UNIQUE (Name)
    );
END;
GO

IF OBJECT_ID(N'dbo.Employees', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Employees
    (
        EmployeeId    INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Employees PRIMARY KEY,
        EmployeeCode  VARCHAR(20) NOT NULL,
        FullName      NVARCHAR(150) NOT NULL,
        DepartmentId  INT NOT NULL CONSTRAINT FK_Employees_Departments REFERENCES dbo.Departments (DepartmentId),
        BasicSalary   DECIMAL(18, 2) NOT NULL,
        DateOfJoining DATE NOT NULL,
        DateOfLeaving DATE NULL,
        CreatedAt     DATETIME2(0) NOT NULL CONSTRAINT DF_Employees_CreatedAt DEFAULT SYSUTCDATETIME(),

        CONSTRAINT UQ_Employees_EmployeeCode UNIQUE (EmployeeCode),
        CONSTRAINT CK_Employees_BasicSalary CHECK (BasicSalary > 0),
        CONSTRAINT CK_Employees_Dates CHECK (DateOfLeaving IS NULL OR DateOfLeaving >= DateOfJoining)
    );

    CREATE INDEX IX_Employees_DepartmentId ON dbo.Employees (DepartmentId);
END;
GO

-- one row per employee per month
IF OBJECT_ID(N'dbo.Attendance', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Attendance
    (
        AttendanceId INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Attendance PRIMARY KEY,
        EmployeeId   INT NOT NULL CONSTRAINT FK_Attendance_Employees REFERENCES dbo.Employees (EmployeeId),
        [Year]       SMALLINT NOT NULL,
        [Month]      TINYINT NOT NULL,
        WorkingDays  TINYINT NOT NULL,
        DaysPresent  TINYINT NOT NULL,
        CreatedAt    DATETIME2(0) NOT NULL CONSTRAINT DF_Attendance_CreatedAt DEFAULT SYSUTCDATETIME(),

        CONSTRAINT UQ_Attendance_Employee_Period UNIQUE (EmployeeId, [Year], [Month]),
        CONSTRAINT CK_Attendance_Month CHECK ([Month] BETWEEN 1 AND 12),
        CONSTRAINT CK_Attendance_Year CHECK ([Year] BETWEEN 2000 AND 2100),
        CONSTRAINT CK_Attendance_WorkingDays CHECK (WorkingDays BETWEEN 1 AND 31),
        CONSTRAINT CK_Attendance_DaysPresent CHECK (DaysPresent BETWEEN 0 AND WorkingDays)
    );

    -- payroll reads the whole month at once
    CREATE INDEX IX_Attendance_Period ON dbo.Attendance ([Year], [Month])
        INCLUDE (EmployeeId, WorkingDays, DaysPresent);
END;
GO

IF OBJECT_ID(N'dbo.PayrollRuns', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PayrollRuns
    (
        PayrollRunId         INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_PayrollRuns PRIMARY KEY,
        [Year]               SMALLINT NOT NULL,
        [Month]              TINYINT NOT NULL,
        EmployeeCount        INT NOT NULL,
        TotalGrossPay        DECIMAL(18, 2) NOT NULL,
        TotalPFDeduction     DECIMAL(18, 2) NOT NULL,
        TotalProfessionalTax DECIMAL(18, 2) NOT NULL,
        TotalNetPay          DECIMAL(18, 2) NOT NULL,
        FinalisedAt          DATETIME2(0) NOT NULL CONSTRAINT DF_PayrollRuns_FinalisedAt DEFAULT SYSUTCDATETIME(),

        -- only one payroll run per month
        CONSTRAINT UQ_PayrollRuns_Period UNIQUE ([Year], [Month]),
        CONSTRAINT CK_PayrollRuns_Month CHECK ([Month] BETWEEN 1 AND 12),
        CONSTRAINT CK_PayrollRuns_Year CHECK ([Year] BETWEEN 2000 AND 2100),
        CONSTRAINT CK_PayrollRuns_EmployeeCount CHECK (EmployeeCount > 0),
        CONSTRAINT CK_PayrollRuns_TotalNetPay CHECK (TotalNetPay = TotalGrossPay - TotalPFDeduction - TotalProfessionalTax)
    );
END;
GO

IF OBJECT_ID(N'dbo.PayrollRunItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PayrollRunItems
    (
        PayrollRunItemId INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_PayrollRunItems PRIMARY KEY,
        PayrollRunId     INT NOT NULL CONSTRAINT FK_PayrollRunItems_PayrollRuns REFERENCES dbo.PayrollRuns (PayrollRunId),
        EmployeeId       INT NOT NULL CONSTRAINT FK_PayrollRunItems_Employees REFERENCES dbo.Employees (EmployeeId),

        -- copy of employee details at the time of the run, so old payslips
        -- don't change if salary / name / department changes later
        EmployeeCode     VARCHAR(20) NOT NULL,
        EmployeeName     NVARCHAR(150) NOT NULL,
        DepartmentName   NVARCHAR(100) NOT NULL,
        BasicSalary      DECIMAL(18, 2) NOT NULL,
        WorkingDays      TINYINT NOT NULL,
        DaysPresent      TINYINT NOT NULL,

        GrossPay         DECIMAL(18, 2) NOT NULL,
        PFDeduction      DECIMAL(18, 2) NOT NULL,
        ProfessionalTax  DECIMAL(18, 2) NOT NULL,
        NetPay           DECIMAL(18, 2) NOT NULL,

        CONSTRAINT UQ_PayrollRunItems_Run_Employee UNIQUE (PayrollRunId, EmployeeId),
        CONSTRAINT CK_PayrollRunItems_Days CHECK (WorkingDays >= 1 AND DaysPresent BETWEEN 0 AND WorkingDays),
        CONSTRAINT CK_PayrollRunItems_Amounts CHECK (GrossPay >= 0 AND PFDeduction >= 0 AND ProfessionalTax >= 0 AND NetPay >= 0),
        CONSTRAINT CK_PayrollRunItems_NetPay CHECK (NetPay = GrossPay - PFDeduction - ProfessionalTax)
    );

    CREATE INDEX IX_PayrollRunItems_EmployeeId ON dbo.PayrollRunItems (EmployeeId);
END;
GO

-- Finalised payroll can't be edited or deleted (also blocks changes made directly from SSMS)
CREATE OR ALTER TRIGGER dbo.TR_PayrollRuns_Immutable
ON dbo.PayrollRuns
INSTEAD OF UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    THROW 51010, N'A finalised payroll run cannot be edited or deleted.', 1;
END;
GO

CREATE OR ALTER TRIGGER dbo.TR_PayrollRunItems_Immutable
ON dbo.PayrollRunItems
INSTEAD OF UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    THROW 51010, N'A finalised payroll run cannot be edited or deleted.', 1;
END;
GO
