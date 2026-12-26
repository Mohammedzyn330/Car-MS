using Fems.Domain.Common;
using Fems.Domain.Organization;

namespace Fems.Domain.Users;

/// <summary>Someone who can sign in with an email and password.</summary>
public sealed class User : Entity
{
    public string Email { get; set; } = "";

    /// <summary>Upper-case copy of the email. Unique, so capital letters cannot create a second account.</summary>
    public string NormalizedEmail { get; set; } = "";

    /// <summary>Salted hash. The password itself is never stored.</summary>
    public string PasswordHash { get; set; } = "";

    /// <summary>Changes with the password. Sessions that carry an old stamp stop working.</summary>
    public string SecurityStamp { get; set; } = "";

    public int AccessFailedCount { get; set; }

    /// <summary>UTC. The account is locked until this time.</summary>
    public DateTime? LockoutEnd { get; set; }

    /// <summary>The admin knows the password, so the user can do nothing until they choose their own.</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>"en" or "ar". Null until the user chooses at the first login (decision Q21).</summary>
    public string? PreferredLanguage { get; set; }

    /// <summary>Null for an account that is not a person, such as the first admin.</summary>
    public long? EmployeeId { get; set; }

    public Employee? Employee { get; }

    public bool IsActive { get; set; } = true;
}
