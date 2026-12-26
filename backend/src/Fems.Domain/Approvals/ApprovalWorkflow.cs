using Fems.Domain.Common;
using Fems.Domain.Expenses;

namespace Fems.Domain.Approvals;

/// <summary>
/// Who approves, in which order. A version is never changed: saving makes a new row, so requests that are
/// already on their way keep the version they started with (BRD 7.2).
/// </summary>
public sealed class ApprovalWorkflow : Entity
{
    public string Name { get; set; } = "";

    public bool IsActive { get; set; } = true;

    public int Version { get; init; } = 1;

    /// <summary>The company's day from which this version is used.</summary>
    public DateOnly ValidFrom { get; init; }

    /// <summary>Only the newest version is offered and used for new requests.</summary>
    public bool IsCurrent { get; set; } = true;

    public long? PreviousId { get; init; }

    public ICollection<ApprovalWorkflowRule> Rules { get; init; } = [];

    public ICollection<ApprovalWorkflowStep> Steps { get; init; } = [];
}

/// <summary>Which requests use the workflow. An empty condition means "any". The lowest priority number wins.</summary>
public sealed class ApprovalWorkflowRule : Entity
{
    public long WorkflowId { get; init; }

    public int Priority { get; init; }

    /// <summary>The amount must be above this.</summary>
    public decimal? MinAmount { get; init; }

    /// <summary>The amount may be at most this.</summary>
    public decimal? MaxAmount { get; init; }

    public long? BranchId { get; init; }

    public long? DepartmentId { get; init; }

    public long? CategoryId { get; init; }

    public ExpenseRequestType? RequestType { get; init; }
}

public enum ApproverType
{
    Role,
    SpecificUser,
    RequesterManager,
    DepartmentManager,
    BranchManager,
}

/// <summary>Where someone with the role must work to approve.</summary>
public enum ApproverScope
{
    Any,
    SameBranch,
    SameDepartment,
}

public sealed class ApprovalWorkflowStep : Entity
{
    public long WorkflowId { get; init; }

    public int StepOrder { get; init; }

    public ApproverType ApproverType { get; init; }

    public long? RoleId { get; init; }

    public long? UserId { get; init; }

    public ApproverScope ScopeRule { get; init; }

    /// <summary>The step is used only for amounts above this.</summary>
    public decimal? MinAmount { get; init; }
}
