using System.Text.Json.Serialization;

namespace Payroll.Models.Entities;

// Employee who should be paid for a month + their attendance.
// WorkingDays / DaysPresent are null when attendance is not entered yet.
public class EmployeeAttendance
{
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public decimal BasicSalary { get; set; }
    public int? WorkingDays { get; set; }
    public int? DaysPresent { get; set; }

    [JsonIgnore]
    public bool HasAttendance => WorkingDays.HasValue && DaysPresent.HasValue;
}
