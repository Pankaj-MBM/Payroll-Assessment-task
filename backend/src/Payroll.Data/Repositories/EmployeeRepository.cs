using System.Data;
using Dapper;
using Payroll.Data.Interfaces;
using Payroll.Models.Entities;

namespace Payroll.Data.Repositories;

public class EmployeeRepository(IDbConnectionFactory connectionFactory) : IEmployeeRepository
{
    public async Task<IReadOnlyList<Employee>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();

        var employees = await connection.QueryAsync<Employee>(new CommandDefinition(
            "dbo.usp_GetEmployees",
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));

        return employees.ToList();
    }
}
