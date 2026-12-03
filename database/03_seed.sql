-- Seed data: 2 departments, 8 employees, attendance for current month and previous month.
-- Dates are based on GETDATE() so the data always fits the current month.
-- Script can be run again safely (inserts only missing rows).
--
-- Some cases are added on purpose for testing:
--   E001 Ravi Sharma  - same numbers as the example in the brief (30000 basic, 24/26 days)
--   E003 Arjun Mehta  - 0 days present in current month
--   E007 Rahul Verma  - left at the end of last month (not paid this month)
--   E008 Ananya Iyer  - joined on 1st of this month (not paid last month)
--   E006 Kavya Reddy  - no attendance for last month, so last month's payroll is blocked

SET NOCOUNT ON;

DECLARE @CurrentMonth DATE = DATEFROMPARTS(YEAR(GETDATE()), MONTH(GETDATE()), 1);
DECLARE @LastMonth DATE = DATEADD(MONTH, -1, @CurrentMonth);

INSERT INTO dbo.Departments (Name)
SELECT v.Name
FROM (VALUES (N'Engineering'), (N'Finance')) v (Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Departments d WHERE d.Name = v.Name);

INSERT INTO dbo.Employees (EmployeeCode, FullName, DepartmentId, BasicSalary, DateOfJoining, DateOfLeaving)
SELECT v.EmployeeCode, v.FullName, d.DepartmentId, v.BasicSalary, v.DateOfJoining, v.DateOfLeaving
FROM (VALUES
        ('E001', N'Ravi Sharma',    N'Engineering', 30000.00, CAST('2022-04-01' AS DATE), CAST(NULL AS DATE)),
        ('E002', N'Priya Nair',     N'Engineering', 55000.00, '2021-07-15', NULL),
        ('E003', N'Arjun Mehta',    N'Engineering', 42000.00, '2023-01-09', NULL),
        ('E004', N'Sneha Kulkarni', N'Finance',     38000.00, '2020-11-02', NULL),
        ('E005', N'Imran Khan',     N'Finance',     47500.00, '2019-06-17', NULL),
        ('E006', N'Kavya Reddy',    N'Finance',     33000.00, '2024-03-04', NULL),
        ('E007', N'Rahul Verma',    N'Engineering', 28000.00, '2020-01-06', EOMONTH(@LastMonth)),
        ('E008', N'Ananya Iyer',    N'Finance',     36000.00, @CurrentMonth, NULL)
     ) v (EmployeeCode, FullName, DepartmentName, BasicSalary, DateOfJoining, DateOfLeaving)
JOIN dbo.Departments d ON d.Name = v.DepartmentName
WHERE NOT EXISTS (SELECT 1 FROM dbo.Employees e WHERE e.EmployeeCode = v.EmployeeCode);

INSERT INTO dbo.Attendance (EmployeeId, [Year], [Month], WorkingDays, DaysPresent)
SELECT e.EmployeeId, YEAR(v.MonthStart), MONTH(v.MonthStart), v.WorkingDays, v.DaysPresent
FROM (VALUES
        -- current month
        ('E001', @CurrentMonth, 26, 24),
        ('E002', @CurrentMonth, 26, 26),
        ('E003', @CurrentMonth, 26, 0),
        ('E004', @CurrentMonth, 26, 22),
        ('E005', @CurrentMonth, 26, 25),
        ('E006', @CurrentMonth, 26, 20),
        ('E008', @CurrentMonth, 26, 23),
        -- last month (E006 missing on purpose)
        ('E001', @LastMonth, 26, 26),
        ('E002', @LastMonth, 26, 25),
        ('E003', @LastMonth, 26, 21),
        ('E004', @LastMonth, 26, 26),
        ('E005', @LastMonth, 26, 24),
        ('E007', @LastMonth, 26, 18)
     ) v (EmployeeCode, MonthStart, WorkingDays, DaysPresent)
JOIN dbo.Employees e ON e.EmployeeCode = v.EmployeeCode
WHERE NOT EXISTS (SELECT 1 FROM dbo.Attendance a
                  WHERE a.EmployeeId = e.EmployeeId
                    AND a.[Year] = YEAR(v.MonthStart)
                    AND a.[Month] = MONTH(v.MonthStart));
GO
