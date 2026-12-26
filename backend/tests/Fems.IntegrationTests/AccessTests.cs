using System.Net;
using System.Net.Http.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Organization;
using Fems.IntegrationTests.Database;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fems.IntegrationTests;

[Collection(DatabaseCollection.Name)]
public sealed class AccessTests(TestDatabase database, SharedApi shared) : IClassFixture<SharedApi>
{
    private const string AdminOnly = "/api/permissions";
    private const string Records = "/api/test/records";

    private static readonly DateOnly LongAgo = SharedApi.LongAgo;

    [Fact]
    public async Task NotSignedIn_Is401()
    {
        (await StatusAsync(shared.CreateClient(), AdminOnly)).Should().Be(HttpStatusCode.Unauthorized);
        (await StatusAsync(shared.CreateClient(), Records)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SignedInWithoutThePermission_Is403()
    {
        var (client, _) = await SignInAsync();
        (await StatusAsync(client, AdminOnly)).Should().Be(HttpStatusCode.Forbidden, "the user has no role");

        (client, _) = await SignInAsync(PermissionKeys.ExpenseViewOwn);
        (await StatusAsync(client, AdminOnly)).Should().Be(HttpStatusCode.Forbidden, "the role lacks this permission");
    }

    [Fact]
    public async Task WithThePermission_IsAllowed()
    {
        var (client, _) = await SignInAsync(PermissionKeys.AdminRolesManage);

        (await client.GetFromJsonAsync<List<PermissionInfo>>(AdminOnly)).Should().HaveCount(31);
    }

    [Fact]
    public async Task RoleChanges_WorkAtTheNextRequest_AndTheNameDoesNotMatter()
    {
        var (client, roleId) = await SignInAsync(PermissionKeys.AdminRolesManage);

        await EditRoleAsync(roleId, role => role.Name = $"Renamed {roleId}");
        (await StatusAsync(client, AdminOnly)).Should().Be(HttpStatusCode.OK);

        await EditRoleAsync(roleId, role => role.IsActive = false);
        (await StatusAsync(client, AdminOnly)).Should().Be(HttpStatusCode.Forbidden);

        await EditRoleAsync(roleId, role => role.IsActive = true);
        (await StatusAsync(client, AdminOnly)).Should().Be(HttpStatusCode.OK);

        await EditRoleAsync(roleId, role => role.Permissions.Clear());
        (await StatusAsync(client, AdminOnly)).Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(-10, null, HttpStatusCode.OK)]
    [InlineData(0, 0, HttpStatusCode.OK)]
    [InlineData(-10, -2, HttpStatusCode.Forbidden)]
    [InlineData(2, null, HttpStatusCode.Forbidden)]
    public async Task Assignment_OnlyCountsBetweenItsDates(int fromDays, int? toDays, HttpStatusCode expected)
    {
        var today = DateOnly.FromDateTime(shared.Clock.GetUtcNow().UtcDateTime.AddHours(3)); // Riyadh
        var (client, _) = await SignInAsync(
            [PermissionKeys.AdminRolesManage], ScopeType.All, null, today.AddDays(fromDays),
            toDays is { } days ? today.AddDays(days) : null);

        (await StatusAsync(client, AdminOnly)).Should().Be(expected);
    }

    [Theory]
    [InlineData(ScopeType.All, null, new long[] { 1, 2, 3, 4 })]
    [InlineData(ScopeType.Branch, 0L, new long[] { 1, 2 })]
    [InlineData(ScopeType.Department, 2L, new long[] { 3 })]
    [InlineData(ScopeType.Own, null, new long[] { 4 })]
    [InlineData(ScopeType.Branch, 2L, new long[0])]
    public async Task Scope_LimitsListsAndSingleRecords(ScopeType scope, long? place, long[] visible)
    {
        var (branches, departments) = await CreatePlacesAsync();
        var placeId = place is { } index ? (scope == ScopeType.Branch ? branches : departments)[index] : (long?)null;
        var (client, _) = await SignInAsync([PermissionKeys.ExpenseViewScope], scope, placeId, LongAgo);

        (await client.GetFromJsonAsync<long[]>(Records)).Should().Equal(visible);
        for (var id = 1; id <= 4; id++)
        {
            (await StatusAsync(client, $"{Records}/{id}")).Should().Be(
                visible.Contains(id) ? HttpStatusCode.OK : HttpStatusCode.NotFound);
        }
    }

    [Fact]
    public async Task Scope_OfAnotherPermission_DoesNotCount()
    {
        var (branches, departments) = await CreatePlacesAsync();
        var (client, _, userId) = await shared.SignInWithUserAsync(
            [PermissionKeys.ExpenseViewScope], ScopeType.Branch, branches[0], LongAgo);
        await shared.AssignAsync(userId, [PermissionKeys.VehicleView], ScopeType.All, null, LongAgo);
        (await client.GetFromJsonAsync<long[]>(Records)).Should().Equal(1, 2);

        await shared.AssignAsync(userId, [PermissionKeys.ExpenseViewScope], ScopeType.Department, departments[2], LongAgo);
        (await client.GetFromJsonAsync<long[]>(Records)).Should().Equal([1, 2, 3], "two roles add up");
    }

    [Fact]
    public async Task EndpointThatForgetsItsPermission_IsRefusedForEveryone()
    {
        var (client, _) = await SignInAsync([.. PermissionKeys.All.Select(p => p.Key)]);

        (await StatusAsync(client, "/api/test/forgotten")).Should().Be(HttpStatusCode.Forbidden);
        (await StatusAsync(client, "/api/does-not-exist")).Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public void EveryRealEndpoint_SaysWhoMayUseIt()
    {
        var silent = shared.Api.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null && e.Metadata.GetMetadata<IAuthorizeData>() is null)
            .Select(e => e.DisplayName);

        silent.Should().OnlyContain(name => name!.Contains(nameof(ScopeTestController)));
    }

    [Theory]
    [InlineData(ScopeType.Branch, null)]
    [InlineData(ScopeType.Department, null)]
    [InlineData(ScopeType.All, 1L)]
    public async Task Database_RefusesAScopeThatMakesNoSense(ScopeType scope, long? branchId)
    {
        var (_, roleId, userId) = await shared.SignInWithUserAsync([], ScopeType.All, null, LongAgo);
        await using var db = database.CreateContext();
        db.Add(new UserRoleAssignment
        {
            UserId = userId, RoleId = roleId, ScopeType = scope, BranchId = branchId, ValidFrom = LongAgo,
        });

        var save = () => db.SaveChangesAsync();

        await save.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Seed_CreatesPermissionsAndStarterRolesOnce()
    {
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync(); // A second update must not add anything.

        (await db.Permissions.Select(p => p.Key).ToListAsync())
            .Should().BeEquivalentTo(PermissionKeys.All.Select(p => p.Key));
        var roles = await db.Roles.Where(r => r.IsSystemSeeded).Include(r => r.Permissions).ToListAsync();
        roles.Should().HaveCount(StarterRoles.All.Count);
        foreach (var role in StarterRoles.All)
        {
            roles.Single(r => r.Name == role.Name).Permissions.Select(p => p.PermissionKey)
                .Should().BeEquivalentTo(role.Permissions);
        }
    }

    [Theory]
    [InlineData("' OR 1=1 --")]
    [InlineData("x@example.test' OR '1'='1")]
    [InlineData("x@example.test'; DROP TABLE Users; --")]
    [InlineData("x@example.test' UNION SELECT * FROM Users --")]
    [InlineData("x@example.test'; UPDATE Users SET IsActive = 0; WAITFOR DELAY '0:0:5' --")]
    public async Task SqlInjection_DoesNothing(string attack)
    {
        await CreatePlacesAsync();
        var (client, _) = await SignInAsync(PermissionKeys.ExpenseViewScope);
        var before = await CountRowsAsync();

        foreach (var (email, password) in new[] { (attack, "any-pass1"), ("x@example.test", attack) })
        {
            (await SharedApi.LoginAsync(shared.CreateClient(), email, password))
                .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        (await StatusAsync(client, $"{Records}/{Uri.EscapeDataString("1 " + attack)}")).Should().Be(HttpStatusCode.NotFound);
        // The two failed logins are in the audit log. Nothing else changed.
        var expected = before.Select(t => t.Name == "AuditLogs" ? t with { Rows = t.Rows + 2 } : t);
        (await CountRowsAsync()).Should().BeEquivalentTo(expected, "every table still exists with the same rows");
        (await StatusAsync(client, Records)).Should().Be(HttpStatusCode.OK);
    }

    private sealed record TableRows(string Name, long Rows);

    private async Task<List<TableRows>> CountRowsAsync()
    {
        await using var db = database.CreateContext();
        return await db.Database.SqlQuery<TableRows>($"""
            SELECT t.name AS Name, SUM(p.rows) AS Rows FROM sys.tables t
            JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0, 1) GROUP BY t.name
            """).ToListAsync();
    }

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, string path) =>
        (await client.GetAsync(path)).StatusCode;

    private Task<(HttpClient Client, long RoleId)> SignInAsync(params string[] permissions) =>
        SignInAsync(permissions, ScopeType.All, null, LongAgo);

    private async Task<(HttpClient Client, long RoleId)> SignInAsync(
        string[] permissions, ScopeType scope, long? placeId, DateOnly from, DateOnly? to = null)
    {
        var (client, roleId, _) = await shared.SignInWithUserAsync(permissions, scope, placeId, from, to);
        return (client, roleId);
    }

    /// <summary>Three branches and three departments, and the test records that belong to them.</summary>
    private async Task<(long[] Branches, long[] Departments)> CreatePlacesAsync()
    {
        await using var db = database.CreateContext();
        var branches = Enumerable.Range(0, 3).Select(_ => new Branch { Code = SharedApi.NewCode(), Name = "Branch" }).ToArray();
        var departments = Enumerable.Range(0, 3)
            .Select(_ => new Department { Code = SharedApi.NewCode(), Name = "Department" }).ToArray();
        db.AddRange(branches);
        db.AddRange(departments);
        await db.SaveChangesAsync();
        var places = (branches.Select(b => b.Id).ToArray(), departments.Select(d => d.Id).ToArray());
        ScopeTestController.Places = places;
        return places;
    }

    private async Task EditRoleAsync(long roleId, Action<Role> edit)
    {
        await using var db = database.CreateContext();
        edit(await db.Roles.Include(r => r.Permissions).SingleAsync(r => r.Id == roleId));
        await db.SaveChangesAsync();
    }
}
