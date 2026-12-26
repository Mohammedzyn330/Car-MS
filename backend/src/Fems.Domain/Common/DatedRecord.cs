namespace Fems.Domain.Common;

/// <summary>Something that holds from one day to another. It is ended, never deleted or overwritten, so the history stays.</summary>
public abstract class DatedRecord : Entity
{
    /// <summary>First day, in company time.</summary>
    public required DateOnly ValidFrom { get; init; }

    /// <summary>Last day, in company time. Null means no end.</summary>
    public DateOnly? ValidTo { get; set; }

    /// <summary>UTC. Set when someone stopped it by hand; it does not count from that moment on.</summary>
    public DateTime? EndedAt { get; set; }
}
