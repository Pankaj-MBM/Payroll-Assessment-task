using Payroll.Models.Entities;

namespace Payroll.Models.Dtos;

// Calculated payroll for a month that has not been run yet. Nothing is saved.
public class PayrollPreviewResponse
{
    public int Month { get; set; }
    public int Year { get; set; }
    public bool CanRun { get; set; }
    public int EmployeeCount { get; set; }
    public decimal TotalGrossPay { get; set; }
    public decimal TotalPFDeduction { get; set; }
    public decimal TotalProfessionalTax { get; set; }
    public decimal TotalNetPay { get; set; }
    public IReadOnlyList<PayrollItem> Items { get; set; } = [];
    public IReadOnlyList<EmployeeAttendance> MissingAttendance { get; set; } = [];
}
