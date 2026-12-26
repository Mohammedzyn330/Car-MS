namespace Fems.Application.Common;

public enum PeriodStatus
{
    Active,
    Upcoming,
    Ended,
}

/// <param name="EndNow">Stops it at this moment instead of at the end of a day.</param>
public sealed record PeriodEndInput(DateOnly? ValidTo, bool EndNow, byte[]? RowVersion);

/// <summary>Records with dates that belong to one owner, for example the roles of a user. Ended records stay in the list.</summary>
public interface IDatedRecordService<in TInput, TView>
{
    Task<IReadOnlyList<TView>> ListAsync(long ownerId, CancellationToken cancellationToken);

    Task<TView> AddAsync(long ownerId, TInput input, CancellationToken cancellationToken);

    Task<TView> ChangeEndAsync(long ownerId, long id, PeriodEndInput input, CancellationToken cancellationToken);
}
