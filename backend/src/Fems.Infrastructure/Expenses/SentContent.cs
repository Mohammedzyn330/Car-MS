using System.Text.Json;
using Fems.Application.Common;
using Fems.Application.Expenses;
using Fems.Domain.Common;
using Fems.Domain.Expenses;

namespace Fems.Infrastructure.Expenses;

/// <summary>The part of a sent version (<see cref="ExpenseRequestVersion.Content"/>) that is read again.</summary>
internal sealed record SentContent(
    long VehicleId, string VehiclePlate, long CategoryId, string CategoryNameEn, string CategoryNameAr,
    DateOnly ExpenseDate, decimal TotalAmount, bool HasVat, decimal? VatRate, decimal? TaxableAmount,
    decimal? VatAmount, int? Odometer, string? SupplierName, string? InvoiceNumber, DateOnly? InvoiceDate,
    string? Remarks, DateTime SubmittedAt, bool DuplicateSuspected, bool IsInvoiceException,
    string? InvoiceExceptionReason)
{
    public static SentContent Read(ExpenseRequestVersion version) =>
        JsonSerializer.Deserialize<SentContent>(version.Content)!;

    public LookupReference Category => new(CategoryId, CategoryNameEn, CategoryNameAr);

    public ReceiptFacts Receipt => new(
        SupplierName, InvoiceNumber is { } number && TextKey.Of(number) is { Length: > 0 } key ? key : null,
        InvoiceDate ?? ExpenseDate, TotalAmount);

    /// <summary>What was approved is no longer what is asked, so everyone has to approve again (decision Q19).</summary>
    public bool NeedsNewApproval(ExpenseRequest request) =>
        request.TotalAmount != TotalAmount || request.VehicleId != VehicleId || request.CategoryId != CategoryId;

    public static EarlierVersion ToEarlier(ExpenseRequestVersion version)
    {
        var sent = Read(version);
        return new EarlierVersion(
            version.VersionNo, sent.SubmittedAt, sent.VehiclePlate, sent.Category, sent.ExpenseDate, sent.TotalAmount,
            sent.Remarks);
    }
}
