using System.Text.Json;
using System.Text.RegularExpressions;
using Fems.Application.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Fems.Infrastructure.Persistence;

internal static partial class SaveExtensions
{
    /// <summary>Saves, and turns a refusal by the database into a message the user can act on.</summary>
    public static async Task SaveOrExplainAsync(this FemsDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new RuleException(RuleCodes.ChangedBySomeoneElse);
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 } sql)
        {
            // The index name ends with the column: IX_Branches_Code.
            var column = UniqueIndex().Match(sql.Message).Groups[1].Value;
            throw new RuleException(
                RuleCodes.Duplicate, column == "" ? null : JsonNamingPolicy.CamelCase.ConvertName(column));
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 547 })
        {
            throw new RuleException(RuleCodes.UnknownReference);
        }
    }

    /// <summary>Starts a transaction. When one is open already, joins it, and that one decides about the commit.</summary>
    public static async Task<JoinedTransaction> BeginOrJoinAsync(this FemsDbContext db, CancellationToken cancellationToken) =>
        new(db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(cancellationToken) : null);

    [GeneratedRegex(@"'IX_\w+?_(\w+)'")]
    private static partial Regex UniqueIndex();
}

/// <param name="own">Null when it joined a transaction of the caller.</param>
internal sealed class JoinedTransaction(IDbContextTransaction? own) : IAsyncDisposable
{
    public Task CommitAsync(CancellationToken cancellationToken) => own?.CommitAsync(cancellationToken) ?? Task.CompletedTask;

    public ValueTask DisposeAsync() => own?.DisposeAsync() ?? ValueTask.CompletedTask;
}
