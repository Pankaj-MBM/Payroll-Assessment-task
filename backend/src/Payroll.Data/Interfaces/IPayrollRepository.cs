using Payroll.Models.Entities;

namespace Payroll.Data.Interfaces;

public interface IPayrollRepository
{
    Task<IReadOnlyList<EmployeeAttendance>> GetEmployeeAttendanceAsync(int month, int year, CancellationToken cancellationToken = default);

    Task<(PayrollRun Run, IReadOnlyList<PayrollItem> Items)> RunPayrollAsync(int month, int year);

    Task<(PayrollRun Run, IReadOnlyList<PayrollItem> Items)?> GetPayrollRunAsync(int month, int year, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<Payslip?> GetPayslipAsync(int payrollRunId, int employeeId, CancellationToken cancellationToken = default);
}
