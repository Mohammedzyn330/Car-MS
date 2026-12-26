using Fems.Application.Common;
using Fems.Application.Organization;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.Infrastructure.Organization;

public static class OrganizationExtensions
{
    public static IServiceCollection AddFemsOrganization(this IServiceCollection services) => services
        .AddScoped<IMasterDataService<BranchInput, BranchView>, BranchService>()
        .AddScoped<IMasterDataService<DepartmentInput, DepartmentView>, DepartmentService>()
        .AddScoped<IMasterDataService<EmployeeInput, EmployeeView>, EmployeeService>()
        .AddScoped<IMasterDataService<VendorInput, VendorView>, VendorService>()
        .AddScoped<IVendorBankService, VendorBankService>()
        .AddScoped<IPickListService, PickListService>();
}
