using Fems.Domain.Expenses;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Expenses;

internal static class DuplicateReceipts
{
    /// <summary>
    /// The requests with the same receipt file or the same facts. Compares with everything that was sent, by anyone.
    /// </summary>
    public static async Task<IReadOnlyList<long>> FindSameReceiptAsync(
        this FemsDbContext db, long requestId, ReceiptFacts own, CancellationToken cancellationToken)
    {
        var sent = db.Set<ExpenseRequest>().Where(r => r.Id != requestId && r.DeletedAt == null
            && r.RequestType == ExpenseRequestType.Reimbursement && r.RequestStatus != RequestStatus.Draft);
        var receipts = db.Set<ExpenseAttachment>()
            .Where(a => a.Kind == AttachmentKind.Invoice && a.RemovedAt == null);
        var ownFiles = receipts.Where(a => a.RequestId == requestId).Select(a => a.File!.Sha256);
        var sameFile = await receipts
            .Where(a => ownFiles.Contains(a.File!.Sha256) && sent.Any(r => r.Id == a.RequestId))
            .Select(a => a.RequestId).ToListAsync(cancellationToken);

        var candidates = await sent
            .Where(r => (own.InvoiceNumberKey != null && r.InvoiceNumberKey == own.InvoiceNumberKey)
                || (r.TotalAmount == own.Amount && (r.InvoiceDate ?? r.ExpenseDate) == own.Date))
            .Select(r => new
            {
                r.Id,
                Receipt = new ReceiptFacts(
                    r.Supplier == null ? r.SupplierName : r.Supplier.Name, r.InvoiceNumberKey,
                    (r.InvoiceDate ?? r.ExpenseDate)!.Value, r.TotalAmount!.Value),
            })
            .ToListAsync(cancellationToken);
        return [.. sameFile.Union(candidates.Where(c => own.LooksLike(c.Receipt)).Select(c => c.Id))];
    }
}
