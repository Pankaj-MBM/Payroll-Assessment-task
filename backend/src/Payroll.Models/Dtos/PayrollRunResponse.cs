using Payroll.Models.Entities;

namespace Payroll.Models.Dtos;

public class PayrollRunResponse
{
    public PayrollRun Run { get; set; } = new();
    public IReadOnlyList<PayrollItem> Items { get; set; } = [];
    public Pagination Pagination { get; set; } = new();
}

public class Pagination
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages { get; set; }
}
