using Payroll.Data.Interfaces;
using Payroll.Models.Entities;
using Payroll.Models.Exceptions;
using Payroll.Services;

namespace Payroll.Tests.Unit;

public class PayrollServiceTests
{
    private readonly FakePayrollRepository _repository = new();
    private readonly PayrollService _service;

    public PayrollServiceTests()
    {
        // "today" is 15 March 2026 for all tests
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 3, 15, 10, 0, 0, TimeSpan.Zero));
        _service = new PayrollService(_repository, clock);
    }

    [Fact]
    public async Task RunPayroll_CurrentMonth_Works()
    {
        _repository.Employees = [CreateEmployee(1, "E001", 26, 24)];

        var result = await _service.RunPayrollAsync(3, 2026);

        Assert.Equal(1, _repository.RunCount);
        Assert.Equal(3, result.Run.Month);
        Assert.Single(result.Items);
    }

    [Theory]
    [InlineData(4, 2026)]
    [InlineData(1, 2027)]
    public async Task RunPayroll_FutureMonth_Throws(int month, int year)
    {
        await Assert.ThrowsAsync<PayrollValidationException>(() => _service.RunPayrollAsync(month, year));
        Assert.Equal(0, _repository.RunCount);
    }

    [Theory]
    [InlineData(0, 2026)]
    [InlineData(13, 2026)]
    [InlineData(1, 1999)]
    public async Task RunPayroll_InvalidMonthOrYear_Throws(int month, int year)
    {
        await Assert.ThrowsAsync<PayrollValidationException>(() => _service.RunPayrollAsync(month, year));
        Assert.Equal(0, _repository.RunCount);
    }

    [Fact]
    public async Task RunPayroll_AlreadyRun_ThrowsConflict()
    {
        _repository.ExistingRun = new PayrollRun { Month = 2, Year = 2026, EmployeeCount = 1 };

        await Assert.ThrowsAsync<PayrollAlreadyExistsException>(() => _service.RunPayrollAsync(2, 2026));
        Assert.Equal(0, _repository.RunCount);
    }

    [Fact]
    public async Task RunPayroll_MissingAttendance_ThrowsWithEmployeeNames()
    {
        _repository.Employees =
        [
            CreateEmployee(1, "E001", 26, 24),
            CreateEmployee(6, "E006", null, null)
        ];

        var ex = await Assert.ThrowsAsync<MissingAttendanceException>(() => _service.RunPayrollAsync(2, 2026));

        Assert.Equal(["E006 Employee 6"], ex.Employees);
        Assert.Equal(0, _repository.RunCount);
    }

    [Fact]
    public async Task RunPayroll_NoEmployees_Throws()
    {
        await Assert.ThrowsAsync<NoEmployeesException>(() => _service.RunPayrollAsync(2, 2026));
        Assert.Equal(0, _repository.RunCount);
    }

    [Fact]
    public async Task GetPreview_CalculatesItemsAndTotals()
    {
        _repository.Employees =
        [
            CreateEmployee(1, "E001", 26, 24, basic: 30000m),
            CreateEmployee(3, "E003", 26, 0, basic: 42000m)
        ];

        var preview = await _service.GetPreviewAsync(3, 2026);

        Assert.True(preview.CanRun);
        Assert.Equal(2, preview.EmployeeCount);
        Assert.Equal(23892m, preview.Items[0].NetPay);
        Assert.Equal(0m, preview.Items[1].NetPay);
        Assert.Equal(27692m, preview.TotalGrossPay);
        Assert.Equal(23892m, preview.TotalNetPay);
    }

    [Fact]
    public async Task GetPreview_MissingAttendance_CannotRun()
    {
        _repository.Employees =
        [
            CreateEmployee(1, "E001", 26, 24),
            CreateEmployee(6, "E006", null, null)
        ];

        var preview = await _service.GetPreviewAsync(2, 2026);

        Assert.False(preview.CanRun);
        Assert.Single(preview.Items);
        Assert.Equal("E006", Assert.Single(preview.MissingAttendance).EmployeeCode);
    }

    [Fact]
    public async Task GetPayrollRun_ReturnsPagination()
    {
        _repository.ExistingRun = new PayrollRun { Month = 2, Year = 2026, EmployeeCount = 7 };

        var result = await _service.GetPayrollRunAsync(2, 2026, page: 2, pageSize: 3);

        Assert.NotNull(result);
        Assert.Equal(2, result.Pagination.Page);
        Assert.Equal(7, result.Pagination.TotalCount);
        Assert.Equal(3, result.Pagination.TotalPages);
    }

    [Fact]
    public async Task GetPayrollRun_NotRunYet_ReturnsNull()
    {
        Assert.Null(await _service.GetPayrollRunAsync(2, 2026, 1, 50));
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task GetPayrollRun_InvalidPaging_Throws(int page, int pageSize)
    {
        await Assert.ThrowsAsync<PayrollValidationException>(() => _service.GetPayrollRunAsync(2, 2026, page, pageSize));
    }

    private static EmployeeAttendance CreateEmployee(int id, string code, int? workingDays, int? daysPresent, decimal basic = 30000m)
    {
        return new EmployeeAttendance
        {
            EmployeeId = id,
            EmployeeCode = code,
            Name = $"Employee {id}",
            Department = "Engineering",
            BasicSalary = basic,
            WorkingDays = workingDays,
            DaysPresent = daysPresent
        };
    }

    private class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private class FakePayrollRepository : IPayrollRepository
    {
        public List<EmployeeAttendance> Employees { get; set; } = [];
        public PayrollRun? ExistingRun { get; set; }
        public int RunCount { get; private set; }

        public Task<IReadOnlyList<EmployeeAttendance>> GetEmployeeAttendanceAsync(int month, int year, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<EmployeeAttendance>>(Employees);

        public Task<(PayrollRun Run, IReadOnlyList<PayrollItem> Items)> RunPayrollAsync(int month, int year)
        {
            RunCount++;
            var run = new PayrollRun { PayrollRunId = 1, Month = month, Year = year, EmployeeCount = Employees.Count };
            IReadOnlyList<PayrollItem> items = Employees.Select(e => new PayrollItem { EmployeeId = e.EmployeeId }).ToList();
            return Task.FromResult((run, items));
        }

        public Task<(PayrollRun Run, IReadOnlyList<PayrollItem> Items)?> GetPayrollRunAsync(int month, int year, int page, int pageSize, CancellationToken cancellationToken = default)
        {
            (PayrollRun, IReadOnlyList<PayrollItem>)? result = ExistingRun == null ? null : (ExistingRun, []);
            return Task.FromResult(result);
        }

        public Task<Payslip?> GetPayslipAsync(int payrollRunId, int employeeId, CancellationToken cancellationToken = default)
            => Task.FromResult<Payslip?>(null);
    }
}
