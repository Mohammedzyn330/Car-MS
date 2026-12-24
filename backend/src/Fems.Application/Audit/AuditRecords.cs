using System.ComponentModel.DataAnnotations;
using Fems.Application.Common;
using Fems.Domain.Audit;

namespace Fems.Application.Audit;

public sealed class AuditQuery
{
    /// <summary>Part of the name of the record, or of the email of the user.</summary>
    [MaxLength(100)]
    public string? Search { get; init; }

    public AuditAction? Action { get; init; }

    [MaxLength(100)]
    public string? EntityType { get; init; }

    /// <summary>First and last day, in company time.</summary>
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    [Range(1, 1_000_000)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

/// <param name="User">The email. Null when nobody was signed in.</param>
/// <param name="IpAddress">Also null for changes by the system itself.</param>
public sealed record AuditView(
    long Id, DateTime At, string? User, AuditAction Action, string EntityType, string? EntityName,
    IReadOnlyDictionary<string, string> OldValues, IReadOnlyDictionary<string, string> NewValues,
    string? IpAddress, string? CorrelationId);

/// <summary>Reading only. Nothing in the program changes or deletes the log.</summary>
public interface IAuditReader
{
    Task<PagedResult<AuditView>> ListAsync(AuditQuery query, CancellationToken cancellationToken);
}
