using Fems.Domain.Common;

namespace Fems.Domain.Expenses;

/// <summary>What identifies a receipt, apart from its file.</summary>
/// <param name="Date">The date on the receipt, or else the day it was paid.</param>
public sealed record ReceiptFacts(string? Supplier, string? InvoiceNumberKey, DateOnly Date, decimal Amount)
{
    /// <summary>
    /// The same supplier with the same receipt number, or with the same date and amount. Two different receipt
    /// numbers are two receipts. Without a supplier nothing is said: equal amounts on one day are too common.
    /// </summary>
    public bool LooksLike(ReceiptFacts other)
    {
        var supplier = TextKey.Of(Supplier ?? "");
        if (supplier.Length == 0 || supplier != TextKey.Of(other.Supplier ?? "")) return false;
        if (InvoiceNumberKey is not null && other.InvoiceNumberKey is not null)
        {
            return InvoiceNumberKey == other.InvoiceNumberKey;
        }

        return Date == other.Date && Amount == other.Amount;
    }
}
