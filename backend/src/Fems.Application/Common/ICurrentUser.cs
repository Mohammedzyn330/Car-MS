namespace Fems.Application.Common;

public interface ICurrentUser
{
    /// <summary>Null when nobody is signed in, for example in a background job.</summary>
    long? UserId { get; }

    /// <summary>Null when the work did not come over the network.</summary>
    string? IpAddress { get; }

    /// <summary>Finds everything that belongs to one request, also in the log file.</summary>
    string? CorrelationId { get; }
}
