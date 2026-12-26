using System.ComponentModel.DataAnnotations;
using Fems.Application.Common;
using Fems.Application.Expenses;
using Fems.Application.Files;
using Fems.Application.Organization;
using Fems.Domain.Approvals;
using Fems.Domain.Expenses;

namespace Fems.Application.Approvals;

/// <summary>The actions of <see cref="ApprovalAction"/> that belong to an approver.</summary>
public enum ApproverDecision
{
    Approve = ApprovalAction.Approve,
    Reject = ApprovalAction.Reject,
    RequestCorrection = ApprovalAction.RequestCorrection,
    RequestInformation = ApprovalAction.RequestInformation,
    DecideFine = ApprovalAction.DecideFine,
}

/// <param name="StepId">
/// The step the approver saw. If someone else decided in the meantime, the decision is refused instead of counting
/// for the next step.
/// </param>
/// <param name="FineLiability">Only for <see cref="ApproverDecision.DecideFine"/>.</param>
public sealed record DecisionInput(
    [Required] long? StepId,
    [Required, EnumDataType(typeof(ApproverDecision))] ApproverDecision? Action,
    [MaxLength(1000)] string? Remarks,
    [EnumDataType(typeof(FineLiability))] FineLiability? FineLiability = null);

public sealed record DecisionView(
    ApprovalAction Action, int StepOrder, string By, string? OnBehalfOf, string? Remarks, DateTime At,
    FineLiability? FineLiability);

/// <param name="IsInvoiceException">Approving also allows the missing receipt.</param>
/// <param name="IsFineDecision">Who pays the fine has to be decided before approving.</param>
public sealed record ApprovalStepView(
    int StepOrder, ApprovalStepState State, bool ByBackup, IReadOnlyList<string> Approvers,
    bool IsInvoiceException, bool IsFineDecision);

/// <summary>What the employee sent last. A correction that is not sent yet is not shown.</summary>
/// <param name="SupplierName">From the list, or as typed.</param>
public sealed record SentRequest(
    ExpenseRequestType RequestType, Reference Vehicle, LookupReference Category, DateOnly ExpenseDate,
    decimal TotalAmount, bool HasVat, decimal? VatRate, decimal? TaxableAmount, decimal? VatAmount, int? Odometer,
    string? SupplierName, string? InvoiceNumber, DateOnly? InvoiceDate, string? Remarks, DateTime SentAt);

public sealed record SentAttachment(long Id, AttachmentKind Kind, string FileName, bool IsImage);

/// <summary>Another request with the same receipt (decision Q49). It does not say whose it is.</summary>
public sealed record SameReceipt(
    string? RequestNo, RequestStatus Status, DateOnly? ExpenseDate, decimal? TotalAmount);

/// <param name="StepId">The step that waits for the signed-in user, or null when there is nothing to decide.</param>
public sealed record ApprovalView(
    long RequestId, string? RequestNo, RequestStatus Status, string Requester, long? StepId,
    IReadOnlyList<ApprovalStepView> Steps, IReadOnlyList<DecisionView> Decisions,
    bool IsInvoiceException, string? InvoiceExceptionReason, FineLiability? FineLiability,
    SentRequest Content, IReadOnlyList<SentAttachment> Attachments, bool DuplicateSuspected,
    IReadOnlyList<SameReceipt> SameReceipts, IReadOnlyList<EarlierVersion> EarlierVersions);

/// <summary>A request in a list.</summary>
/// <param name="WaitsForAnswer">The employee has not answered the last question yet. It can be decided anyway.</param>
/// <param name="MyAction">What the signed-in user did last; only in the list of decisions.</param>
public sealed record ApprovalItem(
    long RequestId, string? RequestNo, RequestStatus Status, ExpenseRequestType RequestType, string Requester,
    string Vehicle, LookupReference Category, decimal TotalAmount, DateTime SentAt, bool DuplicateSuspected,
    bool IsInvoiceException, FineLiability? FineLiability, bool WaitsForAnswer, ApprovalAction? MyAction,
    DateTime? MyActionAt);

/// <summary>For approvers. A request in which the user has no part is "not found".</summary>
public interface IApprovalService
{
    /// <summary>What waits for the signed-in user, also as a backup. Oldest first.</summary>
    Task<IReadOnlyList<ApprovalItem>> WaitingAsync(CancellationToken cancellationToken);

    /// <summary>What the signed-in user has decided. Newest first, 20 on a page.</summary>
    Task<PagedResult<ApprovalItem>> DecidedAsync(int page, CancellationToken cancellationToken);

    Task<FileDownload> OpenAttachmentAsync(long requestId, long attachmentId, CancellationToken cancellationToken);

    Task<ApprovalView> GetAsync(long requestId, CancellationToken cancellationToken);

    Task<ApprovalView> DecideAsync(long requestId, DecisionInput input, CancellationToken cancellationToken);
}
