using Fems.Domain.Common;

namespace Fems.Domain.Users;

/// <summary>Someone who can sign in with an email and password.</summary>
public sealed class User : Entity
{
    public required string Email { get; set; }

    /// <summary>Upper-case copy of the email. Unique, so capital letters cannot create a second account.</summary>
    public string NormalizedEmail { get; set; } = "";

    /// <summary>Salted hash. The password itself is never stored.</summary>
    public string PasswordHash { get; set; } = "";

    /// <summary>Changes with the password. Sessions that carry an old stamp stop working.</summary>
    public string SecurityStamp { get; set; } = "";

    public int AccessFailedCount { get; set; }

    /// <summary>UTC. The account is locked until this time.</summary>
    public DateTime? LockoutEnd { get; set; }

    public bool IsActive { get; set; } = true;
}
