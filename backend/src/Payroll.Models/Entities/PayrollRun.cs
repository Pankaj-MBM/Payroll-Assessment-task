namespace Payroll.Models.Entities;

public class PayrollRun
{
    public int PayrollRunId { get; set; }
    public int Month { get; set; }
    public int Year { get; set; }
    public int EmployeeCount { get; set; }
    public decimal TotalGrossPay { get; set; }
    public decimal TotalPFDeduction { get; set; }
    public decimal TotalProfessionalTax { get; set; }
    public decimal TotalNetPay { get; set; }
    public DateTimeOffset FinalisedAt { get; set; }
}
