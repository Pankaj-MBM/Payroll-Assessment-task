namespace Payroll.Models.Entities;

public class Payslip : PayrollItem
{
    public int PayrollRunId { get; set; }
    public int Month { get; set; }
    public int Year { get; set; }
    public DateTimeOffset FinalisedAt { get; set; }
}
