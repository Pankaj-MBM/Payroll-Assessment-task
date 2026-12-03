using Payroll.Models.Dtos;
using Payroll.Models.Entities;

namespace Payroll.Services.Interfaces;

public interface IPayrollService
{
    Task<PayrollRunResponse> RunPayrollAsync(int month, int year);

    Task<PayrollRunResponse?> GetPayrollRunAsync(int month, int year, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<Payslip?> GetPayslipAsync(int payrollRunId, int employeeId, CancellationToken cancellationToken = default);

    Task<PayrollPreviewResponse> GetPreviewAsync(int month, int year, CancellationToken cancellationToken = default);
}
