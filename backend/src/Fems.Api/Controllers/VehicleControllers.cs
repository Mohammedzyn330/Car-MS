using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Vehicles;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

[Route("api/vehicle-types")]
[RequirePermission(PermissionKeys.VehicleManage)]
public sealed class VehicleTypesController(IMasterDataService<VehicleTypeInput, VehicleTypeView> service)
    : MasterDataController<VehicleTypeInput, VehicleTypeView>(service);

[Route("api/companies")]
[RequirePermission(PermissionKeys.VehicleManage)]
public sealed class CompaniesController(IMasterDataService<CompanyInput, CompanyView> service)
    : MasterDataController<CompanyInput, CompanyView>(service);

[Route("api/vehicle-assignment-types")]
[RequirePermission(PermissionKeys.VehicleManage)]
public sealed class VehicleAssignmentTypesController(
    IMasterDataService<VehicleAssignmentTypeInput, VehicleAssignmentTypeView> service)
    : MasterDataController<VehicleAssignmentTypeInput, VehicleAssignmentTypeView>(service);

[Route("api/vehicles")]
[RequirePermission(
    PermissionKeys.VehicleView, PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign,
    PermissionKeys.VehicleDocumentsManage)]
public sealed class VehiclesController(IMasterDataService<VehicleInput, VehicleView> service)
    : MasterDataController<VehicleInput, VehicleView>(service);

[Route("api/vehicles/{ownerId:long}/assignments")]
[RequirePermission(PermissionKeys.VehicleAssign)]
public sealed class VehicleAssignmentsController(
    IDatedRecordService<VehicleAssignmentInput, VehicleAssignmentView> service)
    : DatedRecordController<VehicleAssignmentInput, VehicleAssignmentView>(service);

[ApiController]
[Route("api/vehicles/{vehicleId:long}/documents")]
public sealed class VehicleDocumentsController(IVehicleDocumentService service) : ControllerBase
{
    /// <summary>Also for employees, who must know when a document of their vehicle runs out.</summary>
    [HttpGet]
    [RequirePermission(
        PermissionKeys.VehicleView, PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign,
        PermissionKeys.VehicleDocumentsManage)]
    public async Task<ActionResult<IReadOnlyList<VehicleDocumentView>>> List(
        long vehicleId, CancellationToken cancellationToken) =>
        Ok(await service.ListAsync(vehicleId, cancellationToken));

    [HttpPost]
    [RequirePermission(PermissionKeys.VehicleDocumentsManage)]
    public async Task<ActionResult<VehicleDocumentView>> Add(
        long vehicleId, VehicleDocumentInput input, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await service.AddAsync(vehicleId, input, cancellationToken));

    [HttpPut("{id:long}")]
    [RequirePermission(PermissionKeys.VehicleDocumentsManage)]
    public async Task<ActionResult<VehicleDocumentView>> Correct(
        long vehicleId, long id, VehicleDocumentInput input, CancellationToken cancellationToken) =>
        Ok(await service.CorrectAsync(vehicleId, id, input, cancellationToken));
}

[ApiController]
[Route("api/vehicles")]
[RequirePermission(PermissionKeys.VehicleAssign)]
public sealed class VehicleDriversController(IVehicleDriverService service) : ControllerBase
{
    [HttpGet("drivers")]
    public async Task<ActionResult<PagedResult<VehicleDriverView>>> List(
        [FromQuery] VehicleDriverQuery query, CancellationToken cancellationToken) =>
        Ok(await service.ListAsync(query, cancellationToken));

    [HttpPut("{vehicleId:long}/driver")]
    public async Task<IActionResult> Set(long vehicleId, VehicleDriverInput input, CancellationToken cancellationToken)
    {
        await service.SetAsync(vehicleId, input, cancellationToken);
        return NoContent();
    }
}
