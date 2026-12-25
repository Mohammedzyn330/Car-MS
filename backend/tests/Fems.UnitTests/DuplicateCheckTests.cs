using Fems.Domain.Expenses;

namespace Fems.UnitTests;

public sealed class DuplicateCheckTests
{
    private static readonly DateOnly Day = new(2026, 5, 1);
    private static readonly ReceiptFacts Sent = new("Al Noor Workshop", "INV77", Day, 100m);

    [Theory]
    [InlineData("al noor  workshop", "INV77", 3, 250, true)] // Same supplier and number.
    [InlineData("Al Noor Workshop", "INV78", 0, 100, false)] // Another number is another receipt.
    [InlineData("Al Noor Workshop", null, 0, 100, true)] // Same date and amount.
    [InlineData("Al Noor Workshop", null, 1, 100, false)]
    [InlineData("Al Noor Workshop", null, 0, 101, false)]
    [InlineData("Other Workshop", "INV77", 0, 100, false)]
    [InlineData(null, "INV77", 0, 100, false)]
    public void Receipt_IsComparedBySupplierNumberDateAndAmount(
        string? supplier, string? number, int daysLater, int amount, bool same)
    {
        new ReceiptFacts(supplier, number, Day.AddDays(daysLater), amount).LooksLike(Sent).Should().Be(same);
    }
}
