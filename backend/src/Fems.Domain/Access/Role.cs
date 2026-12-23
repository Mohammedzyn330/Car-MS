using Fems.Domain.Common;

namespace Fems.Domain.Access;

/// <summary>A named set of permissions. The admin can rename it, so code never checks the name.</summary>
public sealed class Role : Entity
{
    public required string Name { get; set; }

    public string? Description { get; set; }

    /// <summary>One of the starter roles. For information only.</summary>
    public bool IsSystemSeeded { get; init; }

    public bool IsActive { get; set; } = true;

    public ICollection<RolePermission> Permissions { get; init; } = [];
}

public sealed class RolePermission : Entity
{
    public long RoleId { get; init; }

    public required string PermissionKey { get; init; }
}
