namespace Fems.Domain.Common;

/// <summary>Columns every table has. The database layer fills them in; business code never sets them.</summary>
public abstract class Entity
{
    public long Id { get; private set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; private set; }

    /// <summary>User id, or null when the system made the change.</summary>
    public long? CreatedBy { get; private set; }

    /// <summary>UTC. Null until the first change.</summary>
    public DateTime? UpdatedAt { get; private set; }

    public long? UpdatedBy { get; private set; }

    /// <summary>Changes on every save, so two people cannot overwrite each other's work unnoticed.</summary>
    public byte[] RowVersion { get; private set; } = [];
}
