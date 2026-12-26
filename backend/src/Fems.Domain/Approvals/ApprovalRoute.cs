using Fems.Domain.Common;

namespace Fems.Domain.Approvals;

/// <summary>
/// The route of one sent version of a request, worked out when it was sent. Later changes of routes, roles or
/// managers do not change it (BRD 7.2).
/// </summary>
public sealed class ApprovalRouteSnapshot : Entity
{
    public required long RequestId { get; init; }

    /// <summary>The version of the request that was sent.</summary>
    public required int RequestVersionNo { get; init; }

    /// <summary>One version of a route; it is never changed.</summary>
    public required long WorkflowId { get; init; }

    // Where the employee worked when it was sent. An employee who moves does not take the request along.
    public required long BranchId { get; init; }

    public required long DepartmentId { get; init; }

    public ICollection<ApprovalStep> Steps { get; init; } = [];
}

public enum ApprovalStepState
{
    Waiting,

    /// <summary>The step that is asked now.</summary>
    Active,

    /// <summary>The requester would have to approve it. The next step does.</summary>
    Skipped,

    Approved,

    Rejected,
}

public sealed class ApprovalStep : Entity
{
    public long RouteId { get; init; }

    public required int StepOrder { get; init; }

    /// <summary>
    /// The step of the route it comes from. Null for a step that no route asks for, but a missing receipt or a fine does.
    /// </summary>
    public required long? WorkflowStepId { get; init; }

    public required ApprovalStepState State { get; set; }

    /// <summary>Who approves this step also allows the missing receipt (decision Q18).</summary>
    public bool IsInvoiceException { get; set; }

    /// <summary>This step first decides who pays the traffic fine (decisions Q3 and Q26).</summary>
    public bool IsFineDecision { get; set; }

    /// <summary>The backup of the requester approves, because there is no higher level (decision Q14).</summary>
    public required bool ByBackup { get; init; }

    public ICollection<ApprovalStepApprover> Approvers { get; init; } = [];
}

/// <summary>Someone who may approve the step. One of them is enough.</summary>
public sealed class ApprovalStepApprover : Entity
{
    public long StepId { get; init; }

    public required long UserId { get; init; }
}
