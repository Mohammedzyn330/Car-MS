using Fems.Api.Authentication;
using Fems.Api.DTOs;
using Fems.Application.Access;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

/// <summary>The list an admin picks from when editing a role (task 1.5).</summary>
[ApiController]
[Route("api/permissions")]
[RequirePermission(PermissionKeys.AdminRolesManage)]
public sealed class PermissionsController : ControllerBase
{
    [HttpGet]
    public ActionResult<IEnumerable<PermissionResponse>> GetAll() =>
        Ok(PermissionKeys.All.Select(p => new PermissionResponse(p.Key, p.Module, p.Description)));
}
