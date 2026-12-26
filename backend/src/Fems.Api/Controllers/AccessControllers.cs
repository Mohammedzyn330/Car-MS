using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

[Route("api/roles")]
[RequirePermission(PermissionKeys.AdminRolesManage)]
public sealed class RolesController(IMasterDataService<RoleInput, RoleView> service)
    : MasterDataController<RoleInput, RoleView>(service);

[Route("api/users")]
[RequirePermission(PermissionKeys.AdminUsersManage)]
public sealed class UsersController(IMasterDataService<UserInput, UserView> service)
    : MasterDataController<UserInput, UserView>(service);

[Route("api/users/{ownerId:long}/roles")]
[RequirePermission(PermissionKeys.AdminUsersManage)]
public sealed class UserRolesController(IDatedRecordService<UserRoleInput, UserRoleView> service)
    : DatedRecordController<UserRoleInput, UserRoleView>(service);

/// <summary>What has no effect until a second admin confirms it (decision Q47).</summary>
[ApiController]
[Route("api/access-confirmations")]
[RequirePermission(PermissionKeys.AdminUsersManage)]
public sealed class AccessConfirmationsController(IAccessConfirmationService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WaitingAccess>>> List(CancellationToken cancellationToken) =>
        Ok(await service.ListAsync(cancellationToken));

    [HttpPost("{kind}/{id:long}")]
    public async Task<IActionResult> Decide(
        AccessRequestKind kind, long id, AccessDecisionInput input, CancellationToken cancellationToken)
    {
        await service.DecideAsync(kind, id, input, cancellationToken);
        return NoContent();
    }
}

[Route("api/users/{ownerId:long}/backups")]
[RequirePermission(PermissionKeys.AdminUsersManage)]
public sealed class ApproverBackupsController(IDatedRecordService<ApproverBackupInput, ApproverBackupView> service)
    : DatedRecordController<ApproverBackupInput, ApproverBackupView>(service);
