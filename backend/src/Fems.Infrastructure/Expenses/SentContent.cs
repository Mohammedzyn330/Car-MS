using System.Text.Json;
using Fems.Domain.Expenses;

namespace Fems.Infrastructure.Expenses;

/// <summary>The part of a sent version (<see cref="ExpenseRequestVersion.Content"/>) that is read again.</summary>
internal sealed record SentContent(
    long VehicleId, string VehiclePlate, long CategoryId, string CategoryNameEn, string CategoryNameAr,
    DateOnly ExpenseDate, decimal TotalAmount, string? Remarks, DateTime SubmittedAt,
    string? InvoiceExceptionReason)
{
    public static SentContent Read(ExpenseRequestVersion version) =>
        JsonSerializer.Deserialize<SentContent>(version.Content)!;

    /// <summary>What was approved is no longer what is asked, so everyone has to approve again (decision Q19).</summary>
    public bool NeedsNewApproval(ExpenseRequest request) =>
        request.TotalAmount != TotalAmount || request.VehicleId != VehicleId || request.CategoryId != CategoryId;
}
