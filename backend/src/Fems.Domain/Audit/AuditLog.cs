namespace Fems.Domain.Audit;

public enum AuditAction
{
    Added,
    Changed,
    Removed,
    SignedIn,
    SignInFailed,
    SignedOut,

    /// <summary>Someone opened a receipt or document.</summary>
    Opened,
}

/// <summary>
/// Who did what, and when. Kept forever (decision Q22). The database refuses to change or delete a row, so this has
/// no "updated" columns and is not an Entity.
/// </summary>
public sealed class AuditLog
{
    public long Id { get; private set; }

    /// <summary>UTC. The database layer fills it in, like the address and the reference.</summary>
    public DateTime At { get; private set; }

    /// <summary>Null when nobody was signed in: a failed login, or the system itself.</summary>
    public long? UserId { get; init; }

    public required AuditAction Action { get; init; }

    /// <summary>The kind of record, for example Vehicle.</summary>
    public required string EntityType { get; init; }

    /// <summary>Null for a login with an email that no account has.</summary>
    public long? EntityId { get; init; }

    /// <summary>How people call the record, as it was at that moment.</summary>
    public string? EntityName { get; init; }

    /// <summary>JSON: the name of each changed field with its value. Empty fields are left out.</summary>
    public string? OldValues { get; init; }

    public string? NewValues { get; init; }

    public string? IpAddress { get; private set; }

    /// <summary>The same reference as in the log file and in the error messages.</summary>
    public string? CorrelationId { get; private set; }
}
