using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Domain.Access;
using Fems.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>Records with every kind of place and owner, to test the scope rules. Exists only in the tests.</summary>
[ApiController]
[Route("api/test")]
public sealed class ScopeTestController(FemsDbContext db, IAccessService access, ICurrentUser user) : ControllerBase
{
    public sealed record Row(long Id, long? BranchId, long? DepartmentId, long? OwnerId) : IScopedRecord;

    /// <summary>Set by the test. 1: branch 0, department 0 · 2: branch 0, department 1 · 3: branch 1, department 2 · 4: only an owner</summary>
    public static (long[] Branches, long[] Departments) Places { get; set; }

    private async Task<IQueryable<Row>> VisibleAsync()
    {
        var scope = await access.FindScopeAsync([PermissionKeys.ExpenseViewScope], HttpContext.RequestAborted);
        var (b, d) = Places;
        return db.Database.SqlQuery<Row>($"""
            SELECT CAST(Id AS bigint) Id, CAST(BranchId AS bigint) BranchId,
                   CAST(DepartmentId AS bigint) DepartmentId, CAST(OwnerId AS bigint) OwnerId
            FROM (VALUES (1, {b[0]}, {d[0]}, NULL), (2, {b[0]}, {d[1]}, NULL), (3, {b[1]}, {d[2]}, NULL),
                         (4, NULL, NULL, {user.UserId}))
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
