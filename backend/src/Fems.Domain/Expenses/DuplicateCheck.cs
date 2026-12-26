using Fems.Domain.Common;

namespace Fems.Domain.Expenses;

/// <summary>What identifies a receipt, apart from its file.</summary>
/// <param name="Date">The date on the receipt, or else the day it was paid.</param>
public sealed record ReceiptFacts(string? Supplier, string? InvoiceNumberKey, DateOnly Date, decimal Amount)
{
    /// <summary>
    /// The same supplier with the same receipt number, or with the same date and amount. Two different receipt
    /// numbers are two receipts. When a supplier is missing, the same number needs the same date or amount too
    /// (decision Q48). Without a supplier and a number nothing is said: equal amounts on one day are too common.
    /// </summary>
    public bool LooksLike(ReceiptFacts other)
    {
        var (supplier, otherSupplier) = (TextKey.Of(Supplier ?? ""), TextKey.Of(other.Supplier ?? ""));
        var bothNumbers = InvoiceNumberKey is not null && other.InvoiceNumberKey is not null;
        var sameNumber = bothNumbers && InvoiceNumberKey == other.InvoiceNumberKey;
        if (supplier.Length == 0 || otherSupplier.Length == 0)
        {
            return sameNumber && (Date == other.Date || Amount == other.Amount);
        }

        if (supplier != otherSupplier) return false;
        return bothNumbers ? sameNumber : Date == other.Date && Amount == other.Amount;
    }
}
