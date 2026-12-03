using Payroll.Services;

namespace Payroll.Tests.Unit;

public class PayrollCalculatorTests
{
    [Fact]
    public void Calculate_ExampleFromBrief_ReturnsExpectedAmounts()
    {
        // Ravi Sharma: basic 30,000, working days 26, present 24
        var result = PayrollCalculator.Calculate(30000m, 26, 24);

        Assert.Equal(27692m, result.GrossPay);
        Assert.Equal(3600m, result.PFDeduction);
        Assert.Equal(200m, result.ProfessionalTax);
        Assert.Equal(23892m, result.NetPay);
    }

    [Fact]
    public void Calculate_FullAttendance_GrossIsSameAsBasic()
    {
        var result = PayrollCalculator.Calculate(55000m, 26, 26);

        Assert.Equal(new PayCalculation(55000m, 6600m, 200m, 48200m), result);
    }

    [Fact]
    public void Calculate_ZeroDaysPresent_EverythingIsZero()
    {
        var result = PayrollCalculator.Calculate(42000m, 26, 0);

        Assert.Equal(new PayCalculation(0m, 0m, 0m, 0m), result);
    }

    [Fact]
    public void Calculate_GrossLessThanPF_PFIsLimitedToGross()
    {
        // gross = 30000 * 3 / 26 = 3462, full PF would be 3600
        var result = PayrollCalculator.Calculate(30000m, 26, 3);

        Assert.Equal(new PayCalculation(3462m, 3462m, 0m, 0m), result);
    }

    [Fact]
    public void Calculate_GrossCoversPFButNotFullTax_TaxIsWhatIsLeft()
    {
        // gross = 30000 * 1 / 8 = 3750 -> PF 3600, only 150 left for professional tax
        var result = PayrollCalculator.Calculate(30000m, 8, 1);

        Assert.Equal(new PayCalculation(3750m, 3600m, 150m, 0m), result);
    }

    [Fact]
    public void Calculate_FewDaysPresent_NetIsSmallButPositive()
    {
        // gross = 30000 * 4 / 26 = 4615.38 -> 4615
        var result = PayrollCalculator.Calculate(30000m, 26, 4);

        Assert.Equal(new PayCalculation(4615m, 3600m, 200m, 815m), result);
    }

    [Fact]
    public void Calculate_HalfRupee_RoundsUp()
    {
        var result = PayrollCalculator.Calculate(13m, 2, 1); // 6.5

        Assert.Equal(7m, result.GrossPay);
    }

    [Theory]
    [InlineData(30000, 26, 24)]
    [InlineData(47500, 26, 25)]
    [InlineData(12345.67, 31, 17)]
    [InlineData(100000, 22, 1)]
    public void Calculate_AnyValidInput_NetEqualsGrossMinusDeductions(double basic, int workingDays, int daysPresent)
    {
        var result = PayrollCalculator.Calculate((decimal)basic, workingDays, daysPresent);

        Assert.Equal(result.GrossPay - result.PFDeduction - result.ProfessionalTax, result.NetPay);
        Assert.True(result.NetPay >= 0);
    }

    [Theory]
    [InlineData(0, 26, 10)]
    [InlineData(-100, 26, 10)]
    [InlineData(30000, 0, 0)]
    [InlineData(30000, 26, -1)]
    [InlineData(30000, 26, 27)]
    public void Calculate_InvalidInput_Throws(double basic, int workingDays, int daysPresent)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            PayrollCalculator.Calculate((decimal)basic, workingDays, daysPresent));
    }
}
