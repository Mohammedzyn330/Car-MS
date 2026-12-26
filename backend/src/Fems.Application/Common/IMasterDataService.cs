using System.ComponentModel.DataAnnotations;

namespace Fems.Application.Common;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total);

public sealed class ListQuery
{
    [MaxLength(100)]
    public string? Search { get; init; }

    public bool IncludeInactive { get; init; }

    [Range(1, 1_000_000)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

public interface IMasterDataInput
{
    /// <summary>The version the user edited. Needed for changes, empty for new records.</summary>
    byte[]? RowVersion { get; }
}

/// <summary>List, add and change the records of one kind. Nothing is ever deleted.</summary>
public interface IMasterDataService<in TInput, TView> where TInput : IMasterDataInput
{
    Task<PagedResult<TView>> ListAsync(ListQuery query, CancellationToken cancellationToken);

    Task<TView> GetAsync(long id, CancellationToken cancellationToken);

    Task<TView> CreateAsync(TInput input, CancellationToken cancellationToken);

    Task<TView> UpdateAsync(long id, TInput input, CancellationToken cancellationToken);
}
