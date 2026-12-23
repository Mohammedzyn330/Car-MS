using Fems.Domain.Common;

namespace Fems.Domain.Access;

public enum ScopeType
{
    All,
    Branch,
    Department,
    Own,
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
}
