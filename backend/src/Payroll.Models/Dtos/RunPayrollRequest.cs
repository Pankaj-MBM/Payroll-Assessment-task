using System.ComponentModel.DataAnnotations;

namespace Payroll.Models.Dtos;

public class RunPayrollRequest
{
    // nullable so that a missing value gives "is required" instead of "must be between 1 and 12"
    [Required]
    [Range(1, 12)]
    public int? Month { get; set; }

    [Required]
    [Range(2000, 2100)]
    public int? Year { get; set; }
}
