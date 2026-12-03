using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Payroll.Data.Interfaces;
using Payroll.Models.Entities;
using Payroll.Models.Exceptions;

namespace Payroll.Data.Repositories;

public class PayrollRepository(IDbConnectionFactory connectionFactory) : IPayrollRepository
{
    public async Task<IReadOnlyList<EmployeeAttendance>> GetEmployeeAttendanceAsync(
        int month, int year, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();

        var rows = await connection.QueryAsync<EmployeeAttendance>(new CommandDefinition(
            "dbo.usp_GetEmployeeAttendance",
            new { Month = month, Year = year },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));

        return rows.ToList();
    }

    // No cancellation token on purpose - once HR confirms the run it should finish,
    // even if the browser is closed in between.
    public async Task<(PayrollRun Run, IReadOnlyList<PayrollItem> Items)> RunPayrollAsync(int month, int year)
    {
        using var connection = connectionFactory.CreateConnection();

        try
        {
            using var result = await connection.QueryMultipleAsync(
                "dbo.usp_RunPayroll",
                new { Month = month, Year = year },
                commandType: CommandType.StoredProcedure);

            var run = await result.ReadSingleAsync<PayrollRun>();
            var items = (await result.ReadAsync<PayrollItem>()).ToList();
            return (run, items);
        }
        // error numbers are raised by usp_RunPayroll (see 02_stored_procedures.sql)
        catch (SqlException ex) when (ex.Number is 51001 or 51002)
        {
            throw new PayrollValidationException(ex.Message);
        }
        catch (SqlException ex) when (ex.Number is 51003 or 2627 or 2601) // 2627/2601 = unique key violation
        {
            throw new PayrollAlreadyExistsException(month, year);
        }
        catch (SqlException ex) when (ex.Number == 51004)
        {
            throw new MissingAttendanceException(ex.Message, []);
        }
        catch (SqlException ex) when (ex.Number == 51005)
        {
            throw new NoEmployeesException(month, year);
        }
    }

    public async Task<(PayrollRun Run, IReadOnlyList<PayrollItem> Items)?> GetPayrollRunAsync(
        int month, int year, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();

        using var result = await connection.QueryMultipleAsync(new CommandDefinition(
            "dbo.usp_GetPayrollRun",
            new { Month = month, Year = year, PageNumber = page, PageSize = pageSize },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));

        var run = await result.ReadSingleOrDefaultAsync<PayrollRun>();
        var items = (await result.ReadAsync<PayrollItem>()).ToList();

        if (run == null)
            return null;

        return (run, items);
    }

    public async Task<Payslip?> GetPayslipAsync(int payrollRunId, int employeeId, CancellationToken cancellationToken = default)
    {
        using var connection = connectionFactory.CreateConnection();

        return await connection.QuerySingleOrDefaultAsync<Payslip>(new CommandDefinition(
            "dbo.usp_GetPayslip",
            new { PayrollRunId = payrollRunId, EmployeeId = employeeId },
            commandType: CommandType.StoredProcedure,
            cancellationToken: cancellationToken));
    }
}
