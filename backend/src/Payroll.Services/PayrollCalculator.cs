namespace Payroll.Services;

public record PayCalculation(decimal GrossPay, decimal PFDeduction, decimal ProfessionalTax, decimal NetPay);

// Payroll rules from the brief. usp_RunPayroll does the same calculation in SQL.
public static class PayrollCalculator
{
    public const decimal PFRate = 0.12m;
    public const decimal ProfessionalTax = 200m;

    public static PayCalculation Calculate(decimal basicSalary, int workingDays, int daysPresent)
    {
        if (basicSalary <= 0)
            throw new ArgumentOutOfRangeException(nameof(basicSalary), "Basic salary must be more than 0.");
        if (workingDays <= 0)
            throw new ArgumentOutOfRangeException(nameof(workingDays), "Working days must be more than 0.");
        if (daysPresent < 0 || daysPresent > workingDays)
            throw new ArgumentOutOfRangeException(nameof(daysPresent), "Days present must be between 0 and working days.");

        // (Basic / WorkingDays) * DaysPresent - multiplied first so there is only one division
        // and no small precision loss before rounding. Rounded to the nearest rupee like the
        // example in the brief (27,692.31 -> 27,692).
        var gross = RoundToRupee(basicSalary * daysPresent / workingDays);

        // deductions can't be more than gross, otherwise net pay goes negative
        // (e.g. 0 days present: 0 - 3600 - 200 = -3800)
        var pf = Math.Min(RoundToRupee(basicSalary * PFRate), gross);
        var professionalTax = Math.Min(ProfessionalTax, gross - pf);

        var net = gross - pf - professionalTax;

        return new PayCalculation(gross, pf, professionalTax, net);
    }

    // same as ROUND(x, 0) in SQL Server: 0.5 goes up
    private static decimal RoundToRupee(decimal amount) => Math.Round(amount, 0, MidpointRounding.AwayFromZero);
}
