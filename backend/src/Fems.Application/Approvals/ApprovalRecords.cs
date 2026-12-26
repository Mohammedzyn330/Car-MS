using System.ComponentModel.DataAnnotations;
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

/// <param name="StepId">The step that waits for the signed-in user, or null when there is nothing to decide.</param>
public sealed record ApprovalView(
    long RequestId, string? RequestNo, RequestStatus Status, string Requester, long? StepId,
    IReadOnlyList<ApprovalStepView> Steps, IReadOnlyList<DecisionView> Decisions,
    bool IsInvoiceException, string? InvoiceExceptionReason, FineLiability? FineLiability);

/// <summary>For approvers. A request in which the user has no part is "not found".</summary>
public interface IApprovalService
{
    Task<ApprovalView> GetAsync(long requestId, CancellationToken cancellationToken);

    Task<ApprovalView> DecideAsync(long requestId, DecisionInput input, CancellationToken cancellationToken);
}
