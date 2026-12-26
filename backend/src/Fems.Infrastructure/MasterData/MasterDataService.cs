using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Domain.Common;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.MasterData;

/// <summary>The part that is the same for branches, employees, vehicles and so on, including who may see and change what.</summary>
public abstract class MasterDataService<TEntity, TInput, TView>(FemsDbContext db, IAccessService access)
    : IMasterDataService<TInput, TView>
    where TEntity : Entity, new()
    where TInput : IMasterDataInput
{
    protected FemsDbContext Db { get; } = db;

    protected abstract string[] ViewPermissions { get; }

    protected abstract string EditPermission { get; }

    protected abstract Expression<Func<TEntity, bool>> IsActive { get; }

    protected abstract Expression<Func<TEntity, TView>> ToView { get; }

    /// <summary>The records the user may see.</summary>
    protected abstract IQueryable<TEntity> InScope(DataScope scope);

    /// <summary>The records the user may change. Also decides about a new record and about moving one.</summary>
    protected virtual IQueryable<TEntity> Editable(DataScope scope) => InScope(scope);

    protected abstract IQueryable<TEntity> Search(IQueryable<TEntity> records, string text);

    protected abstract IOrderedQueryable<TEntity> Sort(IQueryable<TEntity> records);

    /// <summary>Checks the input and copies it to the record.</summary>
    protected abstract Task ApplyAsync(TEntity record, TInput input, CancellationToken cancellationToken);

    /// <summary>A last check after saving and before the commit. A refusal here undoes the change.</summary>
    protected virtual Task CheckSavedAsync(TEntity record, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>For records of the whole company: only users whose role covers everything may change them.</summary>
    protected IQueryable<TEntity> OnlyWithFullScope(DataScope scope) => Db.Set<TEntity>().Where(_ => scope.All);

    public async Task<PagedResult<TView>> ListAsync(ListQuery query, CancellationToken cancellationToken)
    {
        var records = InScope(await ScopeAsync(ViewPermissions, cancellationToken));
        if (!query.IncludeInactive) records = records.Where(IsActive);
        if (!string.IsNullOrWhiteSpace(query.Search)) records = Search(records, query.Search.Trim());

        var total = await records.CountAsync(cancellationToken);
        var items = await Sort(records).ThenBy(r => r.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(ToView).ToListAsync(cancellationToken);
        return new PagedResult<TView>(items, total);
    }

    public async Task<TView> GetAsync(long id, CancellationToken cancellationToken)
    {
        var scope = await ScopeAsync(ViewPermissions, cancellationToken);
        var found = await InScope(scope).Where(r => r.Id == id).Select(ToView).ToListAsync(cancellationToken);
        return found.Count == 1 ? found[0] : throw new NotFoundException();
    }

    public async Task<TView> CreateAsync(TInput input, CancellationToken cancellationToken)
    {
        var scope = await ScopeAsync([EditPermission], cancellationToken);
        var record = new TEntity();
        await ApplyAsync(record, input, cancellationToken);
        Db.Add(record);
        return await SaveAsync(record, scope, cancellationToken);
    }

    public async Task<TView> UpdateAsync(long id, TInput input, CancellationToken cancellationToken)
    {
        var scope = await ScopeAsync([EditPermission], cancellationToken);
        var record = await Editable(scope).SingleOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new NotFoundException();
        Db.Entry(record).Property(r => r.RowVersion).OriginalValue =
            input.RowVersion ?? throw new RuleException(RuleCodes.ChangedBySomeoneElse);
        await ApplyAsync(record, input, cancellationToken);
        return await SaveAsync(record, scope, cancellationToken);
    }

    private async Task<TView> SaveAsync(TEntity record, DataScope scope, CancellationToken cancellationToken)
    {
        await using var transaction = await Db.Database.BeginTransactionAsync(cancellationToken);
        await Db.SaveOrExplainAsync(cancellationToken);

        // Nobody may create a record outside their scope, or move one there. Without the commit nothing is saved.
        if (!await Editable(scope).AnyAsync(r => r.Id == record.Id, cancellationToken))
        {
            throw new RuleException(RuleCodes.OutsideYourScope);
        }

        await CheckSavedAsync(record, cancellationToken);

        var view = await Db.Set<TEntity>().Where(r => r.Id == record.Id).Select(ToView).SingleAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return view;
    }

    private async Task<DataScope> ScopeAsync(string[] permissions, CancellationToken cancellationToken) =>
        await access.FindScopeAsync(permissions, cancellationToken) ?? throw new AccessDeniedException();
}

internal static class Text
{
    /// <summary>Removes spaces around the text. An empty text becomes null.</summary>
    public static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
