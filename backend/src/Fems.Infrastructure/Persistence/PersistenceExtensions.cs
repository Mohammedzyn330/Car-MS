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

        return services.AddDbContext<FemsDbContext>((provider, options) => options
            .UseFemsSqlServer(configuration.GetConnectionString("Default") ?? throw new InvalidOperationException(
                "The connection string 'Default' is missing. See docs/Dev-Environment.md §3."))
            .AddInterceptors(provider.GetRequiredService<AuditColumnsInterceptor>()));
    }

    /// <summary>SQL Server plus the permissions and starter roles, which are added with every database update.</summary>
    public static DbContextOptionsBuilder UseFemsSqlServer(this DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseSqlServer(connectionString)
            .UseSeeding((db, _) => AccessSeeder.Seed(db))
            .UseAsyncSeeding((db, _, _) =>
            {
                AccessSeeder.Seed(db);
                return Task.CompletedTask;
            });
}
