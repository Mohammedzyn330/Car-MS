using Fems.Domain.Common;
using Fems.Domain.Expenses;

namespace Fems.Domain.Approvals;

public enum ApprovalAction
{
    Approve,

    /// <summary>Ends the request.</summary>
    Reject,

    /// <summary>Back to the employee, who has to change it.</summary>
    RequestCorrection,

    /// <summary>A question to the employee. The request stays at the same step.</summary>
    RequestInformation,

    /// <summary>The employee answered the question.</summary>
    ProvideInformation,

    /// <summary>The employee corrected the request and sent it again.</summary>
    Resubmit,

    /// <summary>Who pays the traffic fine. The request stays at the same step.</summary>
    DecideFine,
}

/// <summary>What an approver decided, and what the employee did about it (BRD 7.3). A row is never changed or deleted.</summary>
public sealed class ApprovalHistory : Entity
{
    public required long RequestId { get; init; }

    /// <summary>Leads to the version of the request and of the route.</summary>
    public required long StepId { get; init; }

    /// <summary>The approval level.</summary>
    public required int StepOrder { get; init; }

    public required long ActorUserId { get; init; }

    /// <summary>The approver whose backup the actor is (decision Q14). Null for an approver of the step.</summary>
    public long? OnBehalfOfUserId { get; init; }

    public required ApprovalAction Action { get; init; }

    public required RequestStatus FromStatus { get; init; }

    public required RequestStatus ToStatus { get; init; }

    /// <summary>What was decided about a traffic fine.</summary>
    public FineLiability? FineLiability { get; init; }

    /// <summary>Always there, except when approving or sending again.</summary>
    public string? Remarks { get; init; }
}
