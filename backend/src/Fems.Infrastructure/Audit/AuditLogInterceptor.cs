using System.Text.Encodings.Web;
using System.Text.Json;
using Fems.Application.Common;
using Fems.Domain.Access;
using Fems.Domain.Audit;
using Fems.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Fems.Infrastructure.Audit;

/// <summary>
/// Writes every change to the audit log, in the transaction of the change: both are saved, or neither is.
/// The rows are written after the change, because a new record has no number before.
/// </summary>
public sealed class AuditLogInterceptor(ICurrentUser currentUser, TimeProvider clock) : SaveChangesInterceptor
{
    internal static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private sealed record Change(EntityEntry Entry, AuditAction Action, Dictionary<string, object?> Old);

    private List<Change> _changes = [];
    private IDbContextTransaction? _transaction;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        var db = eventData.Context!;
        if (Collect(db) && db.Database.CurrentTransaction is null) _transaction = db.Database.BeginTransaction();
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        var db = eventData.Context!;
        if (Collect(db) && db.Database.CurrentTransaction is null)
        {
            _transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        }

        return result;
    }

    // Only the starter records are saved this way, when the database is updated.
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        WriteAsync(eventData.Context!, CancellationToken.None).GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await WriteAsync(eventData.Context!, cancellationToken);
        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => Forget();

    public override Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        Forget();
        return Task.CompletedTask;
    }

    public override void SaveChangesCanceled(DbContextEventData eventData) => Forget();

    public override Task SaveChangesCanceledAsync(
        DbContextEventData eventData, CancellationToken cancellationToken = default)
    {
        Forget();
        return Task.CompletedTask;
    }

    /// <summary>Remembers what is about to change. After saving, the old values are gone.</summary>
    private bool Collect(DbContext db)
    {
        foreach (var entry in db.ChangeTracker.Entries().ToList())
        {
            if (entry is { Entity: AuditLog, State: EntityState.Added })
            {
                entry.Property(nameof(AuditLog.At)).CurrentValue = clock.GetUtcNow().UtcDateTime;
                entry.Property(nameof(AuditLog.IpAddress)).CurrentValue = currentUser.IpAddress;
                entry.Property(nameof(AuditLog.CorrelationId)).CurrentValue = currentUser.CorrelationId;
            }

            AuditAction? action = entry.State switch
            {
                EntityState.Added => AuditAction.Added,
                EntityState.Modified => AuditAction.Changed,
                EntityState.Deleted => AuditAction.Removed,
                _ => null,
            };
            if (action is null || entry.Entity is not Entity) continue;

            if (entry.Entity is RolePermission || !AuditCatalog.LoggedElsewhere.Contains(entry.Metadata.ClrType))
            {
                _changes.Add(new Change(entry, action.Value, action == AuditAction.Added
                    ? []
                    : Logged(entry).ToDictionary(p => p.Metadata.Name, p => p.OriginalValue)));
            }
        }

        return _changes.Count > 0;
    }

    private async Task WriteAsync(DbContext db, CancellationToken cancellationToken)
    {
        if (_changes.Count == 0) return; // Also when this saves the log rows themselves.

        var (changes, transaction) = (_changes, _transaction);
        (_changes, _transaction) = ([], null);
        try
        {
            var rows = new List<AuditLog>();
            var permissions = changes.Where(c => c.Entry.Entity is RolePermission)
                .ToLookup(c => ((RolePermission)c.Entry.Entity).RoleId);
            var roles = changes.Where(c => c.Entry.Entity is Role).Select(c => ((Role)c.Entry.Entity).Id).ToHashSet();

            foreach (var change in changes.Where(c => c.Entry.Entity is not RolePermission))
            {
                var (old, now) = await CompareAsync(db, change, cancellationToken);
                if (change.Entry.Entity is Role role) AddPermissions(permissions[role.Id], old, now);
                if (change.Action == AuditAction.Changed && old.Count == 0 && now.Count == 0) continue;
                rows.Add(ToRow(change.Action, (Entity)change.Entry.Entity,
                    await NameAsync(db, change.Entry, cancellationToken), old, now));
            }

            // A new version of the program can give a starter role a permission without changing the role itself.
            foreach (var group in permissions.Where(g => !roles.Contains(g.Key)))
            {
                var role = await db.FindAsync<Role>([group.Key], cancellationToken);
                var (old, now) = (new Dictionary<string, string>(), new Dictionary<string, string>());
                AddPermissions(group, old, now);
                rows.Add(ToRow(AuditAction.Changed, role!, role!.Name, old, now));
            }

            db.AddRange(rows);
            await db.SaveChangesAsync(cancellationToken);
            foreach (var row in rows) db.Entry(row).State = EntityState.Detached;
            if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            // Without the commit this undoes the change too.
            if (transaction is not null) await transaction.DisposeAsync();
        }
    }

    private static async Task<(Dictionary<string, string> Old, Dictionary<string, string> New)> CompareAsync(
        DbContext db, Change change, CancellationToken cancellationToken)
    {
        var (old, now) = (new Dictionary<string, string>(), new Dictionary<string, string>());
        foreach (var property in Logged(change.Entry))
        {
            var name = property.Metadata.Name;
            var before = change.Old.GetValueOrDefault(name);
            var after = change.Action == AuditAction.Removed ? null : property.CurrentValue;
            if (Equals(before, after)) continue;

            if (await ToTextAsync(db, property.Metadata, before, cancellationToken) is { } oldText) old[name] = oldText;
            if (await ToTextAsync(db, property.Metadata, after, cancellationToken) is { } newText) now[name] = newText;
        }

        return (old, now);
    }

    private static void AddPermissions(
        IEnumerable<Change> changes, Dictionary<string, string> old, Dictionary<string, string> now)
    {
        foreach (var group in changes.GroupBy(c => c.Action))
        {
            var keys = string.Join(", ", group.Select(c => ((RolePermission)c.Entry.Entity).PermissionKey).Order());
            if (group.Key == AuditAction.Added) now["PermissionsAdded"] = keys;
            else old["PermissionsRemoved"] = keys;
        }
    }

    private AuditLog ToRow(
        AuditAction action, Entity record, string name, Dictionary<string, string> old, Dictionary<string, string> now) =>
        new()
        {
            UserId = currentUser.UserId, Action = action, EntityType = record.GetType().Name, EntityId = record.Id,
            EntityName = name.Length > AuditLogConfiguration.NameLength ? name[..AuditLogConfiguration.NameLength] : name,
            OldValues = old.Count == 0 ? null : JsonSerializer.Serialize(old, Json),
            NewValues = now.Count == 0 ? null : JsonSerializer.Serialize(now, Json),
        };

    private static IEnumerable<PropertyEntry> Logged(EntityEntry entry) =>
        entry.Properties.Where(p => AuditCatalog.IsLogged(p.Metadata.Name));

    /// <summary>For example "Omar · 1042". A number of another record says nothing, so that becomes its name.</summary>
    private static async Task<string> NameAsync(DbContext db, EntityEntry entry, CancellationToken cancellationToken)
    {
        var parts = new List<string>();
        foreach (var property in AuditCatalog.Names[entry.Metadata.ClrType])
        {
            var value = entry.Property(property);
            if (await ToTextAsync(db, value.Metadata, value.CurrentValue, cancellationToken) is { } text) parts.Add(text);
        }

        return string.Join(" · ", parts);
    }

    private static async Task<string?> ToTextAsync(
        DbContext db, IProperty property, object? value, CancellationToken cancellationToken)
    {
        var link = property.GetContainingForeignKeys().FirstOrDefault()?.PrincipalEntityType.ClrType;
        if (link is null || value is null)
        {
            return AuditCatalog.ToText(property.DeclaringType.ClrType, property.Name, value);
        }

        var record = await db.FindAsync(link, [value], cancellationToken);
        return record is null ? value.ToString() : await NameAsync(db, db.Entry(record), cancellationToken);
    }

    private void Forget()
    {
        _changes = [];
        _transaction?.Dispose();
        _transaction = null;
    }
}
