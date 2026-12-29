using System.Linq.Expressions;
using Fems.Application.Common;
using Fems.Domain.Common;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.MasterData;

/// <summary>The part that is the same for everything with a first and last day. Only the end can change afterwards.</summary>
public abstract class DatedRecordService<TRecord, TInput, TView>(FemsDbContext db, CompanyClock clock)
    : IDatedRecordService<TInput, TView>
    where TRecord : DatedRecord
{
    protected FemsDbContext Db { get; } = db;

    protected DateOnly Today => clock.Today;

    protected abstract Expression<Func<TRecord, TView>> ToView { get; }

    /// <summary>What the refusal says when two records overlap that may not.</summary>
    protected abstract (string Code, string Field) Overlap { get; }

    /// <summary>Throws when the user may not work with this owner, or the owner does not exist.</summary>
    protected abstract Task CheckOwnerAsync(long ownerId, CancellationToken cancellationToken);

    protected abstract IQueryable<TRecord> OwnedBy(long ownerId);

    /// <summary>Checks the input and makes the record. The dates are checked already.</summary>
    protected abstract Task<TRecord> CreateAsync(long ownerId, TInput input, CancellationToken cancellationToken);

    protected abstract (DateOnly From, DateOnly? To) PeriodOf(TInput input);

    /// <summary>The records that may not hold on the same day as this one.</summary>
    protected abstract IQueryable<TRecord> Rivals(TRecord record);

    /// <summary>Throws when the record may not start on this day.</summary>
    protected virtual void CheckStart(TInput input, DateOnly from)
    {
        if (from < Today) throw new RuleException(RuleCodes.DateInPast, "validFrom");
    }

    /// <summary>Checks the record against the others, when it is new and when its last day changes.</summary>
    protected virtual async Task CheckRulesAsync(TRecord record, CancellationToken cancellationToken)
    {
        if (await OverlapsAsync(Rivals(record), record, cancellationToken))
        {
            throw new RuleException(Overlap.Code, Overlap.Field);
        }
    }

    /// <summary>Saves. Override to check something before and after.</summary>
    protected virtual Task SaveAsync(CancellationToken cancellationToken) => Db.SaveOrExplainAsync(cancellationToken);

    public async Task<IReadOnlyList<TView>> ListAsync(long ownerId, CancellationToken cancellationToken)
    {
        await CheckOwnerAsync(ownerId, cancellationToken);
        return await OwnedBy(ownerId).OrderByDescending(r => r.ValidFrom).ThenByDescending(r => r.Id)
            .Select(ToView).ToListAsync(cancellationToken);
    }

    public virtual async Task<TView> AddAsync(long ownerId, TInput input, CancellationToken cancellationToken)
    {
        await CheckOwnerAsync(ownerId, cancellationToken);
        return await AddCheckedAsync(ownerId, input, cancellationToken);
    }

    /// <summary>Adds without a check of the owner.</summary>
    protected async Task<TView> AddCheckedAsync(long ownerId, TInput input, CancellationToken cancellationToken)
    {
        var (from, to) = PeriodOf(input);
        CheckStart(input, from);
        if (to < from) throw new RuleException(RuleCodes.EndBeforeStart, "validTo");

        var record = await CreateAsync(ownerId, input, cancellationToken);
        await CheckRulesAsync(record, cancellationToken);
        Db.Add(record);
        await SaveAsync(cancellationToken);
        return await ViewAsync(record, cancellationToken);
    }

    public virtual async Task<TView> ChangeEndAsync(
        long ownerId, long id, PeriodEndInput input, CancellationToken cancellationToken)
    {
        await CheckOwnerAsync(ownerId, cancellationToken);
        var record = await OwnedBy(ownerId).SingleOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException();
        if (record.EndedAt is not null || record.ValidTo < Today) throw new RuleException(RuleCodes.AlreadyEnded);
        Db.Entry(record).Property(r => r.RowVersion).OriginalValue =
            input.RowVersion ?? throw new RuleException(RuleCodes.ChangedBySomeoneElse);

        if (input.EndNow)
        {
            record.EndedAt = clock.UtcNow;
        }
        else
        {
            if (input.ValidTo < Today) throw new RuleException(RuleCodes.DateInPast, "validTo");
            if (input.ValidTo < record.ValidFrom) throw new RuleException(RuleCodes.EndBeforeStart, "validTo");
            record.ValidTo = input.ValidTo;
            await CheckRulesAsync(record, cancellationToken);
        }

        await SaveAsync(cancellationToken);
        return await ViewAsync(record, cancellationToken);
    }

    protected static Task<bool> OverlapsAsync(
        IQueryable<TRecord> others, TRecord record, CancellationToken cancellationToken)
    {
        var (id, from, to) = (record.Id, record.ValidFrom, record.ValidTo ?? DateOnly.MaxValue);
        return others.AnyAsync(
            r => r.Id != id && r.EndedAt == null && r.ValidFrom <= to && (r.ValidTo == null || r.ValidTo >= from),
            cancellationToken);
    }

    private Task<TView> ViewAsync(TRecord record, CancellationToken cancellationToken) =>
        Db.Set<TRecord>().Where(r => r.Id == record.Id).Select(ToView).SingleAsync(cancellationToken);
}
