using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

[Route("api/branches")]
[RequirePermission(PermissionKeys.AdminMastersManage)]
public sealed class BranchesController(IMasterDataService<BranchInput, BranchView> service)
    : MasterDataController<BranchInput, BranchView>(service);

[Route("api/departments")]
[RequirePermission(PermissionKeys.AdminMastersManage)]
public sealed class DepartmentsController(IMasterDataService<DepartmentInput, DepartmentView> service)
    : MasterDataController<DepartmentInput, DepartmentView>(service);

[Route("api/employees")]
[RequirePermission(PermissionKeys.AdminMastersManage)]
public sealed class EmployeesController(IMasterDataService<EmployeeInput, EmployeeView> service)
    : MasterDataController<EmployeeInput, EmployeeView>(service);

[Route("api/vendors")]
[RequirePermission(PermissionKeys.AdminMastersManage, PermissionKeys.VendorBankManage)]
public sealed class VendorsController(IMasterDataService<VendorInput, VendorView> service)
    : MasterDataController<VendorInput, VendorView>(service);

[ApiController]
[Route("api/vendors/{vendorId:long}/bank")]
[RequirePermission(PermissionKeys.VendorBankManage)]
public sealed class VendorBankController(IVendorBankService service) : ControllerBase
{
    /// <summary>204 when nothing is saved yet.</summary>
    [HttpGet]
    public async Task<ActionResult<VendorBankView>> Get(long vendorId, CancellationToken cancellationToken) =>
        await service.GetAsync(vendorId, cancellationToken) is { } details ? Ok(details) : NoContent();

    [HttpPut]
    public async Task<ActionResult<VendorBankView>> Save(
        long vendorId, VendorBankInput input, CancellationToken cancellationToken) =>
        Ok(await service.SaveAsync(vendorId, input, cancellationToken));
}
