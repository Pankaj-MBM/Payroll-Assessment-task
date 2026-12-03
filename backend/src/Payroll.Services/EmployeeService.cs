using Payroll.Data.Interfaces;
using Payroll.Models.Entities;
using Payroll.Services.Interfaces;

namespace Payroll.Services;

public class EmployeeService(IEmployeeRepository employeeRepository) : IEmployeeService
{
    public Task<IReadOnlyList<Employee>> GetAllEmployeesAsync(CancellationToken cancellationToken = default)
    {
        return employeeRepository.GetAllAsync(cancellationToken);
    }
}
