using Fems.Application.Access;
using Fems.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.Infrastructure.Access;

public static class AccessExtensions
{
    public static IServiceCollection AddFemsAccess(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CompanySettings>()
            .Bind(configuration.GetSection(CompanySettings.Section))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services
            .AddSingleton<CompanyClock>()
            .AddScoped<IAccessService, AccessService>()
            .AddScoped<AdminGuard>()
            .AddScoped<IAccessConfirmationService, AccessConfirmationService>()
            .AddScoped<IMasterDataService<RoleInput, RoleView>, RoleService>()
            .AddScoped<IMasterDataService<UserInput, UserView>, UserService>()
            .AddScoped<IDatedRecordService<UserRoleInput, UserRoleView>, UserRoleService>()
            .AddScoped<IDatedRecordService<ApproverBackupInput, ApproverBackupView>, ApproverBackupService>();
    }
}
