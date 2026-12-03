using Microsoft.AspNetCore.Mvc;
using Payroll.Models.Entities;
using Payroll.Services.Interfaces;

namespace Payroll.Api.Controllers;

[ApiController]
[Route("api/employees")]
public class EmployeesController(IEmployeeService employeeService) : ControllerBase
{
    // GET api/employees
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<Employee>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEmployees(CancellationToken cancellationToken)
    {
        var employees = await employeeService.GetAllEmployeesAsync(cancellationToken);
        return Ok(employees);
    }
}
