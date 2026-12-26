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

[Route("api/users/{ownerId:long}/backups")]
[RequirePermission(PermissionKeys.AdminUsersManage)]
public sealed class ApproverBackupsController(IDatedRecordService<ApproverBackupInput, ApproverBackupView> service)
    : DatedRecordController<ApproverBackupInput, ApproverBackupView>(service);
