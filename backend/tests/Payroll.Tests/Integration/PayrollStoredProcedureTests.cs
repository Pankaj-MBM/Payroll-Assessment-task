using Dapper;
using Microsoft.Data.SqlClient;
using Payroll.Data;
using Payroll.Data.Repositories;
using Payroll.Models.Exceptions;
using Payroll.Services;

namespace Payroll.Tests.Integration;

// These tests run the real stored procedures on SQL Server (LocalDB).
// To skip them: dotnet test --filter "Category!=Integration"
// Each test uses a different month so they don't affect each other.
[Collection("Database")]
[Trait("Category", "Integration")]
public class PayrollStoredProcedureTests
{
    private static readonly DateTime CurrentMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    private readonly DatabaseFixture _database;
    private readonly PayrollRepository _repository;

    public PayrollStoredProcedureTests(DatabaseFixture database)
    {
        _database = database;
        _repository = new PayrollRepository(new DbConnectionFactory(database.ConnectionString));
    }

    [Fact]
    public async Task RunPayroll_CurrentMonth_SavesCorrectAmounts()
    {
        var (run, items) = await _repository.RunPayrollAsync(CurrentMonth.Month, CurrentMonth.Year);

        // E007 left last month so only 7 of the 8 employees are paid
        Assert.Equal(7, run.EmployeeCount);
        Assert.Equal(7, items.Count);
        Assert.DoesNotContain(items, i => i.EmployeeCode == "E007");

        var ravi = items.Single(i => i.EmployeeCode == "E001");
        Assert.Equal(27692m, ravi.GrossPay);
        Assert.Equal(3600m, ravi.PFDeduction);
        Assert.Equal(200m, ravi.ProfessionalTax);
        Assert.Equal(23892m, ravi.NetPay);

        var arjun = items.Single(i => i.EmployeeCode == "E003"); // 0 days present
        Assert.Equal(0m, arjun.NetPay);

        // SQL and C# calculation must give the same result for every employee
        foreach (var item in items)
        {
            var expected = PayrollCalculator.Calculate(item.BasicSalary, item.WorkingDays, item.DaysPresent);
            Assert.Equal(expected, new PayCalculation(item.GrossPay, item.PFDeduction, item.ProfessionalTax, item.NetPay));
        }

        Assert.Equal(items.Sum(i => i.NetPay), run.TotalNetPay);

        // running the same month again is not allowed
        await Assert.ThrowsAsync<PayrollAlreadyExistsException>(() =>
            _repository.RunPayrollAsync(CurrentMonth.Month, CurrentMonth.Year));
    }

    [Fact]
    public async Task RunPayroll_SameMonthAtTheSameTime_OnlyOneRunIsSaved()
    {
        var month = CurrentMonth.AddMonths(-2);
        await AddAttendanceForAllEmployeesAsync(month);

        var tasks = Enumerable.Range(0, 5).Select(async _ =>
        {
            try
            {
                await _repository.RunPayrollAsync(month.Month, month.Year);
                return true;
            }
            catch (PayrollAlreadyExistsException)
            {
                return false;
            }
        });

        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, results.Count(success => success));

        using var connection = _database.CreateConnection();
        var savedRuns = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.PayrollRuns WHERE [Year] = @Year AND [Month] = @Month",
            new { month.Year, month.Month });
        Assert.Equal(1, savedRuns);
    }

    [Fact]
    public async Task FinalisedRun_CannotBeUpdatedOrDeleted()
    {
        var month = CurrentMonth.AddMonths(-3);
        await AddAttendanceForAllEmployeesAsync(month);
        var (run, _) = await _repository.RunPayrollAsync(month.Month, month.Year);

        string[] queries =
        [
            "UPDATE dbo.PayrollRunItems SET NetPay = 0 WHERE PayrollRunId = @Id",
            "DELETE FROM dbo.PayrollRunItems WHERE PayrollRunId = @Id",
            "UPDATE dbo.PayrollRuns SET EmployeeCount = 1 WHERE PayrollRunId = @Id",
            "DELETE FROM dbo.PayrollRuns WHERE PayrollRunId = @Id"
        ];

        using var connection = _database.CreateConnection();
        foreach (var query in queries)
        {
            var ex = await Assert.ThrowsAsync<SqlException>(() => connection.ExecuteAsync(query, new { Id = run.PayrollRunId }));
            Assert.Equal(51010, ex.Number);
        }
    }

    [Fact]
    public async Task RunPayroll_MissingAttendance_IsBlocked()
    {
        // seed data has no attendance for E006 in the previous month
        var month = CurrentMonth.AddMonths(-1);

        var ex = await Assert.ThrowsAsync<MissingAttendanceException>(() =>
            _repository.RunPayrollAsync(month.Month, month.Year));

        Assert.Contains("E006 Kavya Reddy", ex.Message);
        Assert.Null(await _repository.GetPayrollRunAsync(month.Month, month.Year, 1, 10));
    }

    [Fact]
    public async Task RunPayroll_FutureMonth_IsRejected()
    {
        var month = CurrentMonth.AddMonths(1);

        await Assert.ThrowsAsync<PayrollValidationException>(() => _repository.RunPayrollAsync(month.Month, month.Year));
    }

    [Fact]
    public async Task GetPayslip_WrongRunId_ReturnsNull()
    {
        Assert.Null(await _repository.GetPayslipAsync(999999, 1));
    }

    private async Task AddAttendanceForAllEmployeesAsync(DateTime month)
    {
        using var connection = _database.CreateConnection();
        await connection.ExecuteAsync("""
            INSERT INTO dbo.Attendance (EmployeeId, [Year], [Month], WorkingDays, DaysPresent)
            SELECT e.EmployeeId, @Year, @Month, 26, 20 + e.EmployeeId % 7
            FROM dbo.Employees e
            WHERE e.DateOfJoining <= EOMONTH(DATEFROMPARTS(@Year, @Month, 1))
              AND (e.DateOfLeaving IS NULL OR e.DateOfLeaving >= DATEFROMPARTS(@Year, @Month, 1))
              AND NOT EXISTS (SELECT 1 FROM dbo.Attendance a
                              WHERE a.EmployeeId = e.EmployeeId AND a.[Year] = @Year AND a.[Month] = @Month)
            """, new { month.Year, month.Month });
    }
}
