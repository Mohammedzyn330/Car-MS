using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Domain.Access;
using Fems.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>Stands in for real screens until there is data with a branch (task 1.6). Exists only in the tests.</summary>
[ApiController]
[Route("api/test")]
public sealed class ScopeTestController(FemsDbContext db, IAccessService access, ICurrentUser user) : ControllerBase
{
    public sealed record Row(long Id, long? BranchId, long? DepartmentId, long? OwnerId) : IScopedRecord;

    // 1: branch 10, department 100 · 2: branch 10, department 101 · 3: branch 20, department 200 · 4: nobody's place, but owned
    private async Task<IQueryable<Row>> VisibleAsync()
    {
        var scope = await access.FindScopeAsync(PermissionKeys.ExpenseViewScope, HttpContext.RequestAborted);
        return db.Database.SqlQuery<Row>($"""
            SELECT CAST(Id AS bigint) Id, CAST(BranchId AS bigint) BranchId,
                   CAST(DepartmentId AS bigint) DepartmentId, CAST(OwnerId AS bigint) OwnerId
            FROM (VALUES (1, 10, 100, NULL), (2, 10, 101, NULL), (3, 20, 200, NULL), (4, NULL, NULL, {user.UserId}))
                 r (Id, BranchId, DepartmentId, OwnerId)
            """).WhereInScope(scope!, r => r.OwnerId == user.UserId);
    }

    [HttpGet("records")]
    [RequirePermission(PermissionKeys.ExpenseViewScope)]
    public async Task<ActionResult<List<long>>> List() =>
        Ok(await (await VisibleAsync()).OrderBy(r => r.Id).Select(r => r.Id).ToListAsync());

    [HttpGet("records/{id:long}")]
    [RequirePermission(PermissionKeys.ExpenseViewScope)]
    public async Task<IActionResult> Get(long id) =>
        await (await VisibleAsync()).SingleOrDefaultAsync(r => r.Id == id) is { } row ? Ok(row) : NotFound();

    [HttpGet("forgotten")]
    public IActionResult ForgotToSayWhoMayUseThis() => Ok();
}
