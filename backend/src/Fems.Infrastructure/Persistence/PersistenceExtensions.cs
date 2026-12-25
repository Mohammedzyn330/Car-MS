using Fems.Infrastructure.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Fems.Infrastructure.Persistence;

public static class PersistenceExtensions
{
    /// <summary>Needs an ICurrentUser service from the caller.</summary>
    public static IServiceCollection AddFemsDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<AuditColumnsInterceptor>();
        services.AddScoped<AuditLogInterceptor>();

        return services.AddDbContext<FemsDbContext>((provider, options) => options
            .UseFemsSqlServer(configuration.GetConnectionString("Default") ?? throw new InvalidOperationException(
                "The connection string 'Default' is missing. See docs/Dev-Environment.md §3."))
            .AddInterceptors(
                provider.GetRequiredService<AuditColumnsInterceptor>(),
                provider.GetRequiredService<AuditLogInterceptor>()));
    }

    /// <summary>SQL Server plus the permissions and starter records, which are added with every database update.</summary>
    public static DbContextOptionsBuilder UseFemsSqlServer(this DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseSqlServer(connectionString)
            .UseSeeding((db, _) => Seed(db))
            .UseAsyncSeeding((db, _, _) =>
            {
                Seed(db);
                return Task.CompletedTask;
            });

    private static void Seed(DbContext db)
    {
        AccessSeeder.Seed(db);
        VehicleSeeder.Seed(db);
        ExpenseSeeder.Seed(db);
        WorkflowSeeder.Seed(db);
    }
}
