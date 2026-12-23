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
            .UseSqlServer(configuration.GetConnectionString("Default") ?? throw new InvalidOperationException(
                "The connection string 'Default' is missing. See docs/Dev-Environment.md §3."))
            .AddInterceptors(provider.GetRequiredService<AuditColumnsInterceptor>()));
    }
}
