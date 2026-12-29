using Fems.Application.Common;
using Fems.Application.Imports;
using Fems.Application.Vehicles;
using Fems.Infrastructure.Imports;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.Infrastructure.Vehicles;

public static class VehiclesExtensions
{
    public static IServiceCollection AddFemsVehicles(this IServiceCollection services) => services
        .AddScoped<VehicleAccess>()
        .AddScoped<IMasterDataService<VehicleTypeInput, VehicleTypeView>, VehicleTypeService>()
        .AddScoped<IMasterDataService<VehicleAssignmentTypeInput, VehicleAssignmentTypeView>, VehicleAssignmentTypeService>()
        .AddScoped<IMasterDataService<CompanyInput, CompanyView>, CompanyService>()
        .AddScoped<IMasterDataService<VehicleInput, VehicleView>, VehicleService>()
        .AddScoped<VehicleAssignmentService>()
        .AddScoped<IDatedRecordService<VehicleAssignmentInput, VehicleAssignmentView>>(
            provider => provider.GetRequiredService<VehicleAssignmentService>())
        .AddScoped<IVehicleDocumentService, VehicleDocumentService>()
        .AddScoped<IVehicleFileService, VehicleFileService>()
        .AddScoped<IVehicleDriverService, VehicleDriverService>()
        .AddScoped<ITammImportService, TammImportService>();
}
