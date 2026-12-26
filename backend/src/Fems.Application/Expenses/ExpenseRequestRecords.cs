using System.ComponentModel.DataAnnotations;
using Fems.Application.Common;
using Fems.Application.Files;
using Fems.Application.Organization;
using Fems.Domain.Approvals;
using Fems.Domain.Expenses;

namespace Fems.Application.Expenses;

/// <summary>Everything may be empty: a draft is saved as far as the employee got.</summary>
public sealed record ExpenseRequestInput(
    long? VehicleId,
    long? CategoryId,
    DateOnly? ExpenseDate,
    decimal? TotalAmount,
    bool HasVat,
    [Range(0, 9_999_999)] int? Odometer,
    long? SupplierId,
    [MaxLength(150)] string? SupplierName,
    [MaxLength(1000)] string? Remarks,
    byte[]? RowVersion,
    // Chosen when the request is made; a later change is ignored.
    [EnumDataType(typeof(ExpenseRequestType))] ExpenseRequestType RequestType = ExpenseRequestType.Reimbursement,
    [MaxLength(50)] string? InvoiceNumber = null,
    DateOnly? InvoiceDate = null,
    bool IsInvoiceException = false,
    [MaxLength(500)] string? InvoiceExceptionReason = null);

public sealed record RowVersionInput([Required] byte[]? RowVersion);

public sealed record AttachmentView(long Id, AttachmentKind Kind, string FileName);

public sealed record ExpenseRequestView(
    long Id, string? RequestNo, ExpenseRequestType RequestType, RequestStatus Status, Reference? Vehicle, LookupReference? Category, DateOnly? ExpenseDate,
    decimal? TotalAmount, bool HasVat,
    decimal? VatRate, decimal? TaxableAmount, decimal? VatAmount, int? Odometer, Reference? Supplier, string? SupplierName, string? Remarks,
    IReadOnlyList<AttachmentView> Attachments, DateTime CreatedAt, DateTime? SubmittedAt, byte[] RowVersion,
    string? InvoiceNumber, DateOnly? InvoiceDate, bool DuplicateSuspected,
    IReadOnlyList<RequestDecision> Decisions, int CurrentVersion,
    bool IsInvoiceException, string? InvoiceExceptionReason, FineLiability? FineLiability);

public sealed record AnswerInput([Required, MaxLength(1000)] string Text);

/// <summary>What was sent before the last correction.</summary>
public sealed record EarlierVersion(
    int VersionNo, DateTime SentAt, string Vehicle, LookupReference Category, DateOnly ExpenseDate, decimal TotalAmount,
    string? Remarks);

/// <summary>What was decided, asked and answered, oldest first.</summary>
public sealed record RequestDecision(ApprovalAction Action, string By, string? Remarks, DateTime At, FineLiability? FineLiability);

public sealed record CategoryChoice(
    long Id, string NameEn, string NameAr, string? GroupNameEn, string? GroupNameAr, bool VatByDefault,
    bool RequiresSupplier, bool AdvanceNeedsQuotation);

/// <summary>What the form offers.</summary>
/// <param name="AdvancesOpen">False until management has set the highest advance and the days to settle it.</param>
public sealed record ExpenseChoices(
    IReadOnlyList<Reference> Vehicles, IReadOnlyList<CategoryChoice> Categories, IReadOnlyList<Reference> Suppliers,
    bool AdvancesOpen, decimal? AdvanceMaxAmount);

/// <summary>The signed-in employee's own requests. Nobody else's can be reached here.</summary>
public interface IExpenseRequestService
{
    Task<IReadOnlyList<ExpenseRequestView>> ListAsync(CancellationToken cancellationToken);

    Task<ExpenseRequestView> GetAsync(long id, CancellationToken cancellationToken);

    Task<ExpenseChoices> ChoicesAsync(CancellationToken cancellationToken);

    Task<ExpenseRequestView> CreateAsync(ExpenseRequestInput input, CancellationToken cancellationToken);

    Task<ExpenseRequestView> UpdateAsync(long id, ExpenseRequestInput input, CancellationToken cancellationToken);

    Task<ExpenseRequestView> SubmitAsync(long id, byte[] rowVersion, CancellationToken cancellationToken);

    /// <summary>Answers the question an approver asked.</summary>
    Task<ExpenseRequestView> AnswerAsync(long id, AnswerInput input, CancellationToken cancellationToken);

    /// <summary>Newest first; empty when nothing was corrected.</summary>
    Task<IReadOnlyList<EarlierVersion>> EarlierVersionsAsync(long id, CancellationToken cancellationToken);

    Task DeleteAsync(long id, byte[] rowVersion, CancellationToken cancellationToken);

    Task<ExpenseRequestView> AttachAsync(
        long id, AttachmentKind kind, FileUpload upload, CancellationToken cancellationToken);

    Task<ExpenseRequestView> RemoveAttachmentAsync(long id, long attachmentId, CancellationToken cancellationToken);

    Task<FileDownload> OpenAttachmentAsync(long id, long attachmentId, CancellationToken cancellationToken);
}
