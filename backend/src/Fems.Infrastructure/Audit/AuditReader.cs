using System.Text.Json;
using Fems.Application.Access;
using Fems.Application.Audit;
using Fems.Application.Common;
using Fems.Domain.Audit;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.Infrastructure.Audit;

/// <summary>The log is about the whole company, so it needs a role with the scope All.</summary>
public sealed class AuditReader(FemsDbContext db, IAccessService access, CompanyClock clock) : IAuditReader
{
    public async Task<PagedResult<AuditView>> ListAsync(AuditQuery query, CancellationToken cancellationToken)
    {
        var scope = await access.FindScopeAsync([PermissionKeys.AuditView], cancellationToken);
        if (scope is not { All: true }) throw new AccessDeniedException();

        var rows =
            from log in db.Set<AuditLog>().AsNoTracking()
            join user in db.Users on log.UserId equals user.Id into users
            from user in users.DefaultIfEmpty()
            select new { Log = log, User = user == null ? null : user.Email };
        if (query.Action is { } action) rows = rows.Where(r => r.Log.Action == action);
        if (query.EntityType is { } type) rows = rows.Where(r => r.Log.EntityType == type);
        if (query.From is { } from)
        {
            var start = clock.StartOfDay(from);
            rows = rows.Where(r => r.Log.At >= start);
        }

        if (query.To is { } to && to < DateOnly.MaxValue)
        {
            var end = clock.StartOfDay(to.AddDays(1));
            rows = rows.Where(r => r.Log.At < end);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var text = query.Search.Trim();
            rows = rows.Where(r => r.Log.EntityName!.Contains(text) || r.User!.Contains(text));
        }

        var total = await rows.CountAsync(cancellationToken);
        var page = await rows.OrderByDescending(r => r.Log.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<AuditView>(
            [.. page.Select(r => new AuditView(
                r.Log.Id, r.Log.At, r.User, r.Log.Action, r.Log.EntityType, r.Log.EntityName,
                Read(r.Log.OldValues), Read(r.Log.NewValues), r.Log.IpAddress, r.Log.CorrelationId))],
            total);
    }

    private static Dictionary<string, string> Read(string? values) =>
        values is null ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(values)!;
}

public static class AuditExtensions
{
    public static IServiceCollection AddFemsAudit(this IServiceCollection services) =>
        services.AddScoped<IAuditReader, AuditReader>();
}
