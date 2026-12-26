using Fems.Domain.Common;

namespace Fems.Domain.Access;

public enum ScopeType
{
    All,
    Branch,
    Department,
    Own,
}

/// <summary>What a second admin said about an important role (decision Q47).</summary>
public enum AccessConfirmation
{
    Waiting,
    Confirmed,
    Refused,
}

/// <summary>Gives a user a role for some data and some time. A user can have several.</summary>
public sealed class UserRoleAssignment : DatedRecord
{
    public required long UserId { get; init; }

    public required long RoleId { get; init; }

    public required ScopeType ScopeType { get; init; }

    /// <summary>Only for the scope Branch.</summary>
    public long? BranchId { get; init; }

    /// <summary>Only for the scope Department.</summary>
    public long? DepartmentId { get; init; }

    /// <summary>Null when the role works at once. While it is waiting, or when it was refused, the role gives nothing.</summary>
    public AccessConfirmation? Confirmation { get; set; }
}
