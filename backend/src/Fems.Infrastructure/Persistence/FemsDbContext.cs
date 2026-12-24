using Fems.Domain.Common;
using Fems.Domain.Settings;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Persistence;

public sealed class FemsDbContext(DbContextOptions<FemsDbContext> options) : DbContext(options)
{
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    // Rules for all tables (docs/Phase0-Design.md §3).
    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        configuration.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configuration.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        // Text compares the same on every server: "BR1" and "br1" are duplicates, Arabic is supported.
        model.UseCollation("Latin1_General_100_CI_AS");
        model.ApplyConfigurationsFromAssembly(typeof(FemsDbContext).Assembly);

        foreach (var type in model.Model.GetEntityTypes().Where(t => t.ClrType.IsAssignableTo(typeof(Entity))))
        {
            model.Entity(type.ClrType).Property(nameof(Entity.RowVersion)).IsRowVersion();
        }
    }
}
