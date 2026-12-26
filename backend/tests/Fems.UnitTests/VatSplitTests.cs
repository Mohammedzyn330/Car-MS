using Fems.Domain.Expenses;

namespace Fems.UnitTests;

public sealed class VatSplitTests
{
    [Theory]
    [InlineData(115, 15, 100, 15)]
    [InlineData(230.50, 15, 200.43, 30.07)]
    [InlineData(0.01, 15, 0.01, 0)]
    [InlineData(0.04, 15, 0.03, 0.01)]
    [InlineData(999999999.99, 15, 869565217.38, 130434782.61)]
    [InlineData(0.63, 5, 0.60, 0.03)]
    [InlineData(0.05, 100, 0.02, 0.03)] // Exactly half a halala goes up.
    [InlineData(100, 0, 100, 0)]
    public void Total_IsSplitAndRoundedHalfUp(double total, double rate, double taxable, double vat)
    {
        VatSplit.FromTotal((decimal)total, (decimal)rate).Should().Be(new VatSplit((decimal)taxable, (decimal)vat));
    }

    [Fact]
    public void Parts_AlwaysAddUpToTheTotal()
    {
        for (var halalas = 1; halalas <= 100_000; halalas++)
        {
            var total = halalas / 100m;
            var split = VatSplit.FromTotal(total, 15);
            (split.Taxable + split.Vat).Should().Be(total);
        }
    }
}
