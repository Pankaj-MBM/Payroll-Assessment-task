using Payroll.Data.Interfaces;
using Payroll.Models.Dtos;
using Payroll.Models.Entities;
using Payroll.Models.Exceptions;
using Payroll.Services.Interfaces;

namespace Payroll.Services;

public class PayrollService(IPayrollRepository payrollRepository, TimeProvider timeProvider) : IPayrollService
{
    public const int MaxPageSize = 100;

    public async Task<PayrollRunResponse> RunPayrollAsync(int month, int year)
    {
        ValidateMonthAndYear(month, year);
        ValidateNotFutureMonth(month, year);
        await EnsurePayrollNotRunAsync(month, year);

        var employees = await payrollRepository.GetEmployeeAttendanceAsync(month, year);
        if (employees.Count == 0)
            throw new NoEmployeesException(month, year);

        // checked here to show HR the names; the stored procedure checks it again inside its transaction
        var missing = employees.Where(e => !e.HasAttendance).ToList();
        if (missing.Count > 0)
        {
            throw new MissingAttendanceException(
                $"Attendance is missing for {missing.Count} employee(s). Please enter it before running payroll.",
                missing.Select(e => $"{e.EmployeeCode} {e.Name}").ToList());
        }

        var (run, items) = await payrollRepository.RunPayrollAsync(month, year);

        return new PayrollRunResponse
        {
            Run = run,
            Items = items,
            Pagination = new Pagination { Page = 1, PageSize = items.Count, TotalCount = items.Count, TotalPages = 1 }
        };
    }

    public async Task<PayrollRunResponse?> GetPayrollRunAsync(
        int month, int year, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        ValidateMonthAndYear(month, year);

        if (page < 1)
            throw new PayrollValidationException("Page must be 1 or more.");
        if (pageSize < 1 || pageSize > MaxPageSize)
            throw new PayrollValidationException($"Page size must be between 1 and {MaxPageSize}.");

        var result = await payrollRepository.GetPayrollRunAsync(month, year, page, pageSize, cancellationToken);
        if (result == null)
            return null;

        var (run, items) = result.Value;

        return new PayrollRunResponse
        {
            Run = run,
            Items = items,
            Pagination = new Pagination
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = run.EmployeeCount,
                TotalPages = (int)Math.Ceiling(run.EmployeeCount / (double)pageSize)
            }
        };
    }

    public Task<Payslip?> GetPayslipAsync(int payrollRunId, int employeeId, CancellationToken cancellationToken = default)
    {
        return payrollRepository.GetPayslipAsync(payrollRunId, employeeId, cancellationToken);
    }

    // Shows what the payroll will be before running it (a run can't be changed later).
    public async Task<PayrollPreviewResponse> GetPreviewAsync(int month, int year, CancellationToken cancellationToken = default)
    {
        ValidateMonthAndYear(month, year);
        ValidateNotFutureMonth(month, year);
        await EnsurePayrollNotRunAsync(month, year, cancellationToken);

        var employees = await payrollRepository.GetEmployeeAttendanceAsync(month, year, cancellationToken);

        var items = employees.Where(e => e.HasAttendance).Select(CalculateItem).ToList();
        var missing = employees.Where(e => !e.HasAttendance).ToList();

        return new PayrollPreviewResponse
        {
            Month = month,
            Year = year,
            CanRun = employees.Count > 0 && missing.Count == 0,
            EmployeeCount = items.Count,
            TotalGrossPay = items.Sum(i => i.GrossPay),
            TotalPFDeduction = items.Sum(i => i.PFDeduction),
            TotalProfessionalTax = items.Sum(i => i.ProfessionalTax),
            TotalNetPay = items.Sum(i => i.NetPay),
            Items = items,
            MissingAttendance = missing
        };
    }

    private static PayrollItem CalculateItem(EmployeeAttendance employee)
    {
        var workingDays = employee.WorkingDays!.Value;
        var daysPresent = employee.DaysPresent!.Value;
        var pay = PayrollCalculator.Calculate(employee.BasicSalary, workingDays, daysPresent);

        return new PayrollItem
        {
            EmployeeId = employee.EmployeeId,
            EmployeeCode = employee.EmployeeCode,
            Name = employee.Name,
            Department = employee.Department,
            BasicSalary = employee.BasicSalary,
            WorkingDays = workingDays,
            DaysPresent = daysPresent,
            GrossPay = pay.GrossPay,
            PFDeduction = pay.PFDeduction,
            ProfessionalTax = pay.ProfessionalTax,
            NetPay = pay.NetPay
        };
    }

    private async Task EnsurePayrollNotRunAsync(int month, int year, CancellationToken cancellationToken = default)
    {
        var existing = await payrollRepository.GetPayrollRunAsync(month, year, 1, 1, cancellationToken);
        if (existing != null)
            throw new PayrollAlreadyExistsException(month, year);
    }

    private static void ValidateMonthAndYear(int month, int year)
    {
        if (month < 1 || month > 12)
            throw new PayrollValidationException("Month must be between 1 and 12.");
        if (year < 2000 || year > 2100)
            throw new PayrollValidationException("Year must be between 2000 and 2100.");
    }

    // current month is allowed (HR runs it at month end), future months are not
    private void ValidateNotFutureMonth(int month, int year)
    {
        var today = timeProvider.GetLocalNow();
        if (year > today.Year || (year == today.Year && month > today.Month))
            throw new PayrollValidationException("Payroll cannot be run for a future month.");
    }
}
