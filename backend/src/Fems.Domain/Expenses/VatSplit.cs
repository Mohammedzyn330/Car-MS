namespace Fems.Domain.Expenses;

/// <summary>A total split into the part without VAT and the VAT. Together they are always the total.</summary>
public readonly record struct VatSplit(decimal Taxable, decimal Vat)
{
    /// <summary>
    /// The total includes VAT, as written on the receipt. The VAT is rounded half-up to halalas, once,
    /// and the rest is the taxable amount (decisions Q4 and Q17). A rate of 0 means no VAT.
    /// </summary>
    /// <param name="ratePercent">For example 15.</param>
    public static VatSplit FromTotal(decimal total, decimal ratePercent)
    {
        var vat = decimal.Round(total * ratePercent / (100 + ratePercent), 2, MidpointRounding.AwayFromZero);
        return new VatSplit(total - vat, vat);
    }
}
