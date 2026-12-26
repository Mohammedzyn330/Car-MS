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
    [InlineData(null, "INV77", 0, 250, true)] // No supplier: same number and date (Q48).
    [InlineData(" - ", "INV77", 3, 100, true)] // Or same number and amount.
    [InlineData(null, "INV77", 3, 250, false)] // The number alone is not enough.
    [InlineData(null, "INV78", 0, 100, false)]
    [InlineData(null, null, 0, 100, false)] // Equal amounts on one day are too common.
    public void Receipt_IsComparedBySupplierNumberDateAndAmount(
        string? supplier, string? number, int daysLater, int amount, bool same)
    {
        var receipt = new ReceiptFacts(supplier, number, Day.AddDays(daysLater), amount);

        receipt.LooksLike(Sent).Should().Be(same);
        Sent.LooksLike(receipt).Should().Be(same);
    }

    [Theory]
    [InlineData("INV77", 0, true)]
    [InlineData("INV78", 0, false)]
    [InlineData(null, 0, false)]
    public void Receipts_WithoutAnySupplier_AreComparedByNumber(string? number, int daysLater, bool same) =>
        new ReceiptFacts(null, number, Day.AddDays(daysLater), 100m).LooksLike(Sent with { Supplier = null })
            .Should().Be(same);
}
