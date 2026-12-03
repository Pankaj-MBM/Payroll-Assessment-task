using Payroll.Models.Entities;

namespace Payroll.Services.Interfaces;

public interface IEmployeeService
{
    Task<IReadOnlyList<Employee>> GetAllEmployeesAsync(CancellationToken cancellationToken = default);
}
