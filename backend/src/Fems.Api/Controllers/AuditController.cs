using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Audit;
using Fems.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

[ApiController]
[Route("api/audit-log")]
[RequirePermission(PermissionKeys.AuditView)]
public sealed class AuditController(IAuditReader log) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditView>>> List(
        [FromQuery] AuditQuery query, CancellationToken cancellationToken) =>
        Ok(await log.ListAsync(query, cancellationToken));
}
