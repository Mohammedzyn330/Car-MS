using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Organization;
using Fems.IntegrationTests.Database;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>Users, their roles and backups, and the roles themselves, through the API (task 1.5).</summary>
[Collection(DatabaseCollection.Name)]
public sealed partial class AccessAdminTests(TestDatabase database, SharedApi shared) : IClassFixture<SharedApi>
{
    private const string NewPassword = "Own-choice-pass2";

    private DateOnly Today => DateOnly.FromDateTime(shared.Clock.GetUtcNow().UtcDateTime.AddHours(3)); // Riyadh

    private async Task<HttpClient> AdminAsync(
        ScopeType scope = ScopeType.All, long? placeId = null, params string[] permissions) =>
        (await shared.SignInWithUserAsync(
            permissions is [] ? [PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage] : permissions,
            scope, placeId, SharedApi.LongAgo)).Client;

    [Theory]
    [InlineData("/api/roles", PermissionKeys.AdminRolesManage, PermissionKeys.AdminUsersManage)]
    [InlineData("/api/users", PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage)]
    [InlineData("/api/users/{0}/roles", PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage)]
    [InlineData("/api/users/{0}/backups", PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage)]
    [InlineData("/api/access-confirmations", PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage)]
    [InlineData("/api/pick-lists/roles", PermissionKeys.AdminUsersManage, PermissionKeys.AdminMastersManage)]
    [InlineData("/api/pick-lists/users", PermissionKeys.AdminUsersManage, PermissionKeys.AdminMastersManage)]
    public async Task EachEndpoint_NeedsItsPermission(string pathFormat, string right, string wrong)
    {
        var userId = (await shared.SignInWithUserAsync([], ScopeType.All, null, SharedApi.LongAgo)).UserId;
        var path = string.Format(pathFormat, userId);

        (await shared.CreateClient().GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await (await AdminAsync(permissions: wrong)).GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await (await AdminAsync(permissions: right)).GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AdminOfOneBranch_CannotManageAccessOfTheCompany()
    {
        var branchAdmin = await AdminAsync(ScopeType.Branch, await CreateBranchAsync());
        var user = await CreateUserAsync(await AdminAsync());
        var role = await RoleIdAsync("Accountant");

        (await ItemsAsync(branchAdmin, "/api/users")).Should().BeEmpty();
        (await ItemsAsync(branchAdmin, "/api/roles")).Should().BeEmpty();
        await SendAsync(branchAdmin, HttpMethod.Post, "/api/users", UserInput(), HttpStatusCode.Conflict);
        await SendAsync(branchAdmin, HttpMethod.Post, "/api/roles", RoleInput(), HttpStatusCode.Conflict);
        await SendAsync(branchAdmin, HttpMethod.Post, $"/api/users/{user.Id}/roles", RoleGrant(role), HttpStatusCode.Forbidden);
        (await branchAdmin.GetAsync($"/api/users/{user.Id}/backups")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Role_CanBeAddedRenamedChangedAndDeactivated_AndWorksAtTheNextRequest()
    {
        var admin = await AdminAsync();
        var input = RoleInput(PermissionKeys.AdminMastersManage, PermissionKeys.VehicleView);
        var created = await SendAsync(admin, HttpMethod.Post, "/api/roles", input, HttpStatusCode.Created);
        var path = $"/api/roles/{Id(created)}";
        Keys(created).Should().Equal(PermissionKeys.AdminMastersManage, PermissionKeys.VehicleView);

        var user = await CreateUserAsync(admin);
        await GiveAsync(admin, $"/api/users/{user.Id}/roles", RoleGrant(Id(created)));
        var client = await SignInWithOwnPasswordAsync(user.Email);
        (await client.GetAsync("/api/branches")).StatusCode.Should().Be(HttpStatusCode.OK);

        input["name"] = $"محاسب {SharedApi.NewCode()}";
        input["rowVersion"] = Version(created);
        var renamed = await SendAsync(admin, HttpMethod.Put, path, input, HttpStatusCode.OK);
        (await client.GetAsync("/api/branches")).StatusCode.Should().Be(HttpStatusCode.OK, "the name has no meaning");

        input["permissions"] = new[] { PermissionKeys.VehicleView, PermissionKeys.VehicleView };
        input["rowVersion"] = Version(renamed);
        var changed = await SendAsync(admin, HttpMethod.Put, path, input, HttpStatusCode.OK);
        Keys(changed).Should().Equal(PermissionKeys.VehicleView);
        (await client.GetAsync("/api/branches")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Version(changed).Should().NotBe(Version(renamed));
        await SendAsync(admin, HttpMethod.Put, path, input, HttpStatusCode.Conflict); // The old version.

        input["isActive"] = false;
        input["rowVersion"] = Version(changed);
        await SendAsync(admin, HttpMethod.Put, path, input, HttpStatusCode.OK);
        (await PermissionsAsync(client)).Should().BeEmpty();
        (await RefusedAsync(admin, $"/api/users/{user.Id}/roles", RoleGrant(Id(created))))
            .Should().Be(("unknown_reference", "roleId"));
    }

    [Fact]
    public async Task Role_WithUnknownPermissionOrUsedName_IsRefused()
    {
        var admin = await AdminAsync();

        (await RefusedAsync(admin, "/api/roles", RoleInput("admin.everything"))).Should().Be(("unknown_reference", "permissions"));
        var input = RoleInput();
        input["name"] = "accountant";
        (await RefusedAsync(admin, "/api/roles", input)).Should().Be(("duplicate", "name"));
    }

    [Fact]
    public async Task NewUser_CanDoNothingBeforeChoosingAnOwnPassword()
    {
        var admin = await AdminAsync();
        var user = await CreateUserAsync(admin);
        await GiveAsync(admin, $"/api/users/{user.Id}/roles", RoleGrant(await RoleIdAsync("Admin")));

        var client = shared.CreateClient();
        var session = await (await SharedApi.LoginAsync(client, user.Email)).Content.ReadFromJsonAsync<JsonElement>();
        session.GetProperty("mustChangePassword").GetBoolean().Should().BeTrue();
        session.GetProperty("permissions").EnumerateArray().Should().BeEmpty();
        (await client.GetAsync("/api/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await ChangePasswordAsync(client, SharedApi.WrongPassword, NewPassword)).Should().Be(("wrong_password", "currentPassword"));
        (await ChangePasswordAsync(client, SharedApi.Password, SharedApi.Password)).Should().Be(("same_password", "newPassword"));
        (await ChangePasswordAsync(client, SharedApi.Password, "short1")).Should().Be(("weak_password", "newPassword"));
        (await ChangePasswordAsync(client, SharedApi.Password, "only-letters")).Should().Be(("weak_password", "newPassword"));
        (await client.GetAsync("/api/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await ChangePasswordAsync(client, SharedApi.Password, NewPassword)).Should().BeNull();
        (await client.GetAsync("/api/users")).StatusCode.Should().Be(HttpStatusCode.OK, "the session goes on");
        (await client.GetFromJsonAsync<JsonElement>("/api/auth/session"))
            .GetProperty("mustChangePassword").GetBoolean().Should().BeFalse();
        (await SharedApi.LoginAsync(shared.CreateClient(), user.Email)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ChangePassword_CountsWrongTries_AndEndsOtherSessions()
    {
        var user = await CreateUserAsync(await AdminAsync());
        var other = await SignInWithOwnPasswordAsync(user.Email);
        var client = shared.CreateClient();
        await SharedApi.LoginAsync(client, user.Email, NewPassword);

        (await ChangePasswordAsync(client, NewPassword, "Another-pass3")).Should().BeNull();
        (await other.GetAsync("/api/auth/session")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        for (var i = 1; i <= 4; i++)
        {
            (await ChangePasswordAsync(client, SharedApi.WrongPassword, NewPassword))!.Value.Code.Should().Be("wrong_password");
        }

        (await ChangePasswordAsync(client, SharedApi.WrongPassword, NewPassword))!.Value.Code.Should().Be("account_locked");
        (await shared.CreateClient().PostAsJsonAsync("/api/auth/password", new { currentPassword = "x", newPassword = "y" }))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TemporaryPassword_ForAForgottenOne_UnlocksAndEndsTheSession()
    {
        var admin = await AdminAsync();
        var user = await CreateUserAsync(admin);
        var client = await SignInWithOwnPasswordAsync(user.Email);
        for (var i = 1; i <= 5; i++) await SharedApi.LoginAsync(shared.CreateClient(), user.Email, SharedApi.WrongPassword);
        var locked = await admin.GetFromJsonAsync<JsonElement>($"/api/users/{user.Id}");
        locked.GetProperty("isLocked").GetBoolean().Should().BeTrue();
        locked.GetProperty("mustChangePassword").GetBoolean().Should().BeFalse();

        var input = UserInput(user.Email);
        input["temporaryPassword"] = "weak";
        input["rowVersion"] = Version(locked);
        (await RefusedAsync(admin, $"/api/users/{user.Id}", input, HttpMethod.Put)).Should().Be(("weak_password", "temporaryPassword"));
        input["temporaryPassword"] = "Temporary-pass4";
        var reset = await SendAsync(admin, HttpMethod.Put, $"/api/users/{user.Id}", input, HttpStatusCode.OK);

        reset.GetProperty("isLocked").GetBoolean().Should().BeFalse();
        reset.GetProperty("mustChangePassword").GetBoolean().Should().BeTrue();
        reset.GetRawText().Should().NotContain("Temporary-pass4").And.NotContainEquivalentOf("hash");
        (await client.GetAsync("/api/auth/session")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SharedApi.LoginAsync(shared.CreateClient(), user.Email, "Temporary-pass4")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task User_ChangeWithoutPassword_KeepsIt_AndDeactivatingEndsTheSession()
    {
        var admin = await AdminAsync();
        var user = await CreateUserAsync(admin);
        var client = await SignInWithOwnPasswordAsync(user.Email);
        var current = await admin.GetFromJsonAsync<JsonElement>($"/api/users/{user.Id}");
        var input = UserInput($"new-{user.Email}");
        input["temporaryPassword"] = null;
        input["employeeId"] = await CreateEmployeeAsync();
        input["rowVersion"] = Version(current);

        var changed = await SendAsync(admin, HttpMethod.Put, $"/api/users/{user.Id}", input, HttpStatusCode.OK);
        changed.GetProperty("employee").GetProperty("name").GetString().Should().StartWith("Test Driver (");
        (await client.GetAsync("/api/auth/session")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SharedApi.LoginAsync(shared.CreateClient(), $"new-{user.Email}", NewPassword)).StatusCode.Should().Be(HttpStatusCode.OK);

        var second = UserInput();
        second["employeeId"] = input["employeeId"];
        (await RefusedAsync(admin, "/api/users", second)).Should().Be(("duplicate", "employeeId"));

        input["isActive"] = false;
        input["rowVersion"] = Version(changed);
        await SendAsync(admin, HttpMethod.Put, $"/api/users/{user.Id}", input, HttpStatusCode.OK);
        (await client.GetAsync("/api/auth/session")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ItemsAsync(admin, $"/api/users?search={user.Email}")).Should().BeEmpty();
        (await ItemsAsync(admin, $"/api/users?includeInactive=true&search={user.Email}")).Should().HaveCount(1);
    }

    [Fact]
    public async Task NewUser_WithUsedEmailOrNoPassword_IsRefused()
    {
        var admin = await AdminAsync();
        var user = await CreateUserAsync(admin);
        (await RefusedAsync(admin, "/api/users", UserInput($" {user.Email.ToUpperInvariant()}".Trim()))).Should().Be(("duplicate", "email"));

        var input = UserInput();
        input["temporaryPassword"] = null;
        (await RefusedAsync(admin, "/api/users", input)).Should().Be(("weak_password", "temporaryPassword"));
        input["email"] = "not-an-email";
        await SendAsync(admin, HttpMethod.Post, "/api/users", input, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UserRole_ForOneBranch_LimitsTheData()
    {
        var admin = await AdminAsync();
        var (mine, other) = (await CreateBranchAsync(), await CreateBranchAsync());
        var user = await CreateUserAsync(admin);
        var grant = RoleGrant(await RoleIdAsync("Admin"));
        grant["scopeType"] = "Branch";
        (await RefusedAsync(admin, $"/api/users/{user.Id}/roles", grant)).Should().Be(("unknown_reference", "branchId"));
        grant["branchId"] = mine;
        grant["departmentId"] = 999; // Not used for this scope.

        var added = await GiveAsync(admin, $"/api/users/{user.Id}/roles", grant);

        added.GetProperty("branch").GetProperty("id").GetInt64().Should().Be(mine);
        added.GetProperty("department").ValueKind.Should().Be(JsonValueKind.Null);
        var client = await SignInWithOwnPasswordAsync(user.Email);
        (await ItemsAsync(client, "/api/branches")).Select(Id).Should().Equal(mine);
        (await client.GetAsync($"/api/branches/{other}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task UserRole_EndedNow_StopsAtOnceAndStaysInTheHistory()
    {
        var admin = await AdminAsync();
        var user = await CreateUserAsync(admin);
        var path = $"/api/users/{user.Id}/roles";
        var grant = RoleGrant(await RoleIdAsync("Admin"));
        var added = await GiveAsync(admin, path, grant);
        var client = await SignInWithOwnPasswordAsync(user.Email);
        (await client.GetAsync("/api/users")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await RefusedAsync(admin, path, grant)).Should().Be(("already_has_role", "roleId"));

        await SendAsync(admin, HttpMethod.Put, $"{path}/{Id(added)}/end", new() { ["endNow"] = true }, HttpStatusCode.Conflict);
        var end = new Dictionary<string, object?> { ["endNow"] = true, ["rowVersion"] = Version(added) };
        var ended = await SendAsync(admin, HttpMethod.Put, $"{path}/{Id(added)}/end", end, HttpStatusCode.OK);

        ended.GetProperty("status").GetString().Should().Be("Ended");
        (await client.GetAsync("/api/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        end["rowVersion"] = Version(ended);
        (await RefusedAsync(admin, $"{path}/{Id(added)}/end", end, HttpMethod.Put))!.Value.Code.Should().Be("already_ended");
        await SendAsync(admin, HttpMethod.Post, path, grant, HttpStatusCode.Created);
        (await admin.GetFromJsonAsync<JsonElement>(path)).EnumerateArray().Select(r => r.GetProperty("status").GetString())
            .Should().Equal("Active", "Ended");
        (await admin.DeleteAsync($"{path}/{Id(added)}")).IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task UserRole_Dates_AreChecked()
    {
        var admin = await AdminAsync();
        var user = await CreateUserAsync(admin);
        var path = $"/api/users/{user.Id}/roles";
        var grant = RoleGrant(await RoleIdAsync("Accountant"), Today.AddDays(-1));
        (await RefusedAsync(admin, path, grant)).Should().Be(("date_in_past", "validFrom"));
        grant = RoleGrant(await RoleIdAsync("Accountant"), Today.AddDays(5), Today.AddDays(4));
        (await RefusedAsync(admin, path, grant)).Should().Be(("end_before_start", "validTo"));

        grant["validTo"] = Today.AddDays(10);
        var added = await SendAsync(admin, HttpMethod.Post, path, grant, HttpStatusCode.Created);
        added.GetProperty("status").GetString().Should().Be("Upcoming");
        await SendAsync(
            admin, HttpMethod.Post, path, RoleGrant(await RoleIdAsync("Accountant"), Today.AddDays(11)), HttpStatusCode.Created);

        var end = new Dictionary<string, object?> { ["validTo"] = Today.AddDays(11), ["rowVersion"] = Version(added) };
        (await RefusedAsync(admin, $"{path}/{Id(added)}/end", end, HttpMethod.Put))!.Value.Code.Should().Be("already_has_role");
        end["validTo"] = Today.AddDays(6);
        var changed = await SendAsync(admin, HttpMethod.Put, $"{path}/{Id(added)}/end", end, HttpStatusCode.OK);
        changed.GetProperty("validTo").GetString().Should().Be(Today.AddDays(6).ToString("yyyy-MM-dd"));

        var otherUser = await CreateUserAsync(admin);
        end["rowVersion"] = Version(changed);
        await SendAsync(admin, HttpMethod.Put, $"/api/users/{otherUser.Id}/roles/{Id(added)}/end", end, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Backup_IsSomeoneElse_AndOnlyOneAtATime()
    {
        var admin = await AdminAsync();
        var (user, first, second) = (await CreateUserAsync(admin), await CreateUserAsync(admin), await CreateUserAsync(admin));
        var path = $"/api/users/{user.Id}/backups";
        Dictionary<string, object?> Backup(long id, int from, int? to) => new()
        {
            ["backupUserId"] = id, ["validFrom"] = Today.AddDays(from), ["validTo"] = to is { } days ? Today.AddDays(days) : null,
        };

        (await RefusedAsync(admin, path, Backup(user.Id, 0, null))).Should().Be(("own_backup", "backupUserId"));
        (await RefusedAsync(admin, path, Backup(long.MaxValue, 0, null))).Should().Be(("unknown_reference", "backupUserId"));
        var added = await SendAsync(admin, HttpMethod.Post, path, Backup(first.Id, 0, 7), HttpStatusCode.Created);
        (await RefusedAsync(admin, path, Backup(second.Id, 7, 9)))!.Value.Code.Should().Be("backup_overlaps");
        await SendAsync(admin, HttpMethod.Post, path, Backup(second.Id, 8, null), HttpStatusCode.Created);

        added.GetProperty("backup").GetProperty("name").GetString().Should().Be(first.Email);
        (await admin.GetFromJsonAsync<JsonElement>(path)).EnumerateArray().Select(b => b.GetProperty("status").GetString())
            .Should().Equal("Upcoming", "Active");
    }

    [Fact]
    public async Task LastAdmin_CannotBeRemovedInAnyWay()
    {
        await using (var db = database.CreateContext())
        {
            await db.Users.ExecuteUpdateAsync(set => set.SetProperty(u => u.IsActive, false)); // Admins of other tests.
        }

        var (admin, roleId, userId) = await shared.SignInWithUserAsync(
            [PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage], ScopeType.All, null, SharedApi.LongAgo);
        var user = await admin.GetFromJsonAsync<JsonElement>($"/api/users/{userId}");
        var role = await admin.GetFromJsonAsync<JsonElement>($"/api/roles/{roleId}");
        var grant = (await admin.GetFromJsonAsync<JsonElement>($"/api/users/{userId}/roles"))[0];

        var userInput = UserInput(user.GetProperty("email").GetString());
        userInput["temporaryPassword"] = null;
        userInput["isActive"] = false;
        userInput["rowVersion"] = Version(user);
        var roleInput = RoleInput(PermissionKeys.AdminUsersManage);
        roleInput["rowVersion"] = Version(role);
        var end = new Dictionary<string, object?> { ["endNow"] = true, ["rowVersion"] = Version(grant) };
        var laterEnd = new Dictionary<string, object?> { ["validTo"] = Today.AddDays(3), ["rowVersion"] = Version(grant) };

        async Task ShouldRefuseAsync(string path, Dictionary<string, object?> input) =>
            (await RefusedAsync(admin, path, input, HttpMethod.Put))!.Value.Code.Should().Be("last_admin");
        await ShouldRefuseAsync($"/api/users/{userId}", userInput);
        await ShouldRefuseAsync($"/api/roles/{roleId}", roleInput);
        await ShouldRefuseAsync($"/api/users/{userId}/roles/{Id(grant)}/end", end);
        await ShouldRefuseAsync($"/api/users/{userId}/roles/{Id(grant)}/end", laterEnd);
        (await admin.GetAsync("/api/users")).StatusCode.Should().Be(HttpStatusCode.OK, "nothing was saved");

        await shared.SignInWithUserAsync(
            [PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage], ScopeType.All, null, SharedApi.LongAgo);
        await SendAsync(admin, HttpMethod.Put, $"/api/users/{userId}/roles/{Id(grant)}/end", end, HttpStatusCode.OK);
    }

    [Fact]
    public async Task Admin_CannotGiveOrExtendOwnRole_ButAnotherAdminCan()
    {
        var (admin, _, userId) = await shared.SignInWithUserAsync(
            [PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage], ScopeType.All, null, SharedApi.LongAgo);
        var other = await AdminAsync();
        var path = $"/api/users/{userId}/roles";
        var input = RoleGrant(await RoleIdAsync("Finance Manager"), Today, Today.AddDays(5));

        (await RefusedAsync(admin, path, input)).Should().Be(("own_role", "roleId"));
        (await PermissionsAsync(admin)).Should().NotContain(PermissionKeys.VendorBankManage, "nothing was saved");
        var given = await SendAsync(other, HttpMethod.Post, path, input, HttpStatusCode.Created);

        var end = new Dictionary<string, object?> { ["validTo"] = Today.AddDays(6), ["rowVersion"] = Version(given) };
        (await RefusedAsync(admin, $"{path}/{Id(given)}/end", end, HttpMethod.Put)).Should().Be(("own_role", "validTo"));
        end["validTo"] = null;
        (await RefusedAsync(admin, $"{path}/{Id(given)}/end", end, HttpMethod.Put)).Should().Be(("own_role", "validTo"));
        end["validTo"] = Today.AddDays(2);
        var shorter = await SendAsync(admin, HttpMethod.Put, $"{path}/{Id(given)}/end", end, HttpStatusCode.OK);
        end["rowVersion"] = Version(shorter);
        end["validTo"] = Today.AddDays(9);
        // Finance Manager can approve and pay, so it is given again and confirmed (decision Q47).
        (await RefusedAsync(other, $"{path}/{Id(given)}/end", end, HttpMethod.Put)).Should().Be(("give_role_again", "validTo"));
        await SendAsync(other, HttpMethod.Post, path,
            RoleGrant(await RoleIdAsync("Finance Manager"), Today.AddDays(3), Today.AddDays(9)), HttpStatusCode.Created);
        await SendAsync(admin, HttpMethod.Put, $"{path}/{Id(given)}/end",
            new() { ["endNow"] = true, ["rowVersion"] = Version(shorter) }, HttpStatusCode.OK);
    }

    [Fact]
    public async Task Admin_CannotNameThemselvesAsBackup_ButAnotherAdminCan()
    {
        var (admin, _, userId) = await shared.SignInWithUserAsync(
            [PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage], ScopeType.All, null, SharedApi.LongAgo);
        var other = await AdminAsync();
        var path = $"/api/users/{(await CreateUserAsync(other)).Id}/backups";
        var input = new Dictionary<string, object?>
        {
            ["backupUserId"] = userId, ["validFrom"] = Today, ["validTo"] = Today.AddDays(5),
        };

        (await RefusedAsync(admin, path, input)).Should().Be(("you_as_backup", "backupUserId"));
        var given = await SendAsync(other, HttpMethod.Post, path, input, HttpStatusCode.Created);

        var end = new Dictionary<string, object?> { ["validTo"] = Today.AddDays(6), ["rowVersion"] = Version(given) };
        (await RefusedAsync(admin, $"{path}/{Id(given)}/end", end, HttpMethod.Put)).Should().Be(("you_as_backup", "validTo"));
        end["validTo"] = null;
        (await RefusedAsync(admin, $"{path}/{Id(given)}/end", end, HttpMethod.Put)).Should().Be(("you_as_backup", "validTo"));
        end["validTo"] = Today.AddDays(2);
        var shorter = await SendAsync(admin, HttpMethod.Put, $"{path}/{Id(given)}/end", end, HttpStatusCode.OK);
        end["rowVersion"] = Version(shorter);
        end["validTo"] = Today.AddDays(9);
        var longer = await SendAsync(other, HttpMethod.Put, $"{path}/{Id(given)}/end", end, HttpStatusCode.OK);
        await SendAsync(admin, HttpMethod.Put, $"{path}/{Id(given)}/end",
            new() { ["endNow"] = true, ["rowVersion"] = Version(longer) }, HttpStatusCode.OK);
    }

    [Fact]
    public async Task Admin_CannotChangeTheEmployeeOfTheirOwnLogin_ButAnotherAdminCan()
    {
        var (admin, _, userId) = await shared.SignInWithUserAsync(
            [PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage], ScopeType.All, null, SharedApi.LongAgo);
        var other = await AdminAsync();
        var path = $"/api/users/{userId}";
        var (first, second) = (await CreateEmployeeAsync(), await CreateEmployeeAsync());
        var current = await admin.GetFromJsonAsync<JsonElement>(path);

        Dictionary<string, object?> Input(long? employeeId)
        {
            var input = UserInput(current.GetProperty("email").GetString());
            (input["temporaryPassword"], input["employeeId"], input["rowVersion"]) = (null, employeeId, Version(current));
            return input;
        }

        (await RefusedAsync(admin, path, Input(first), HttpMethod.Put)).Should().Be(("own_employee_link", "employeeId"));
        current = await SendAsync(other, HttpMethod.Put, path, Input(first), HttpStatusCode.OK);
        (await RefusedAsync(admin, path, Input(second), HttpMethod.Put)).Should().Be(("own_employee_link", "employeeId"));
        (await RefusedAsync(admin, path, Input(null), HttpMethod.Put)).Should().Be(("own_employee_link", "employeeId"));
        // Everything else about the own login may still change.
        await SendAsync(admin, HttpMethod.Put, path, Input(first), HttpStatusCode.OK);
    }

    [Fact]
    public async Task Admin_CannotAddPermissionsToAnOwnRole_ButAnotherAdminCan()
    {
        var (admin, _, userId) = await shared.SignInWithUserAsync(
            [PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage], ScopeType.All, null, SharedApi.LongAgo);
        var other = await AdminAsync();
        var input = RoleInput(PermissionKeys.VehicleView, PermissionKeys.AuditView);
        var role = await SendAsync(admin, HttpMethod.Post, "/api/roles", input, HttpStatusCode.Created);
        var path = $"/api/roles/{Id(role)}";
        // It only starts tomorrow, but then the admin would have it.
        var given = await SendAsync(
            other, HttpMethod.Post, $"/api/users/{userId}/roles", RoleGrant(Id(role), Today.AddDays(1)), HttpStatusCode.Created);

        async Task<JsonElement> ChangeAsync(HttpClient client, bool active, params string[] permissions)
        {
            (input["isActive"], input["permissions"], input["rowVersion"]) = (active, permissions, Version(role));
            return role = await SendAsync(client, HttpMethod.Put, path, input, HttpStatusCode.OK);
        }

        async Task ShouldRefuseAsync(params string[] permissions)
        {
            (input["isActive"], input["permissions"], input["rowVersion"]) = (true, permissions, Version(role));
            (await RefusedAsync(admin, path, input, HttpMethod.Put)).Should().Be(("own_role_permissions", "permissions"));
        }

        await ShouldRefuseAsync(PermissionKeys.VehicleView, PermissionKeys.AuditView, PermissionKeys.VendorBankManage);
        await ShouldRefuseAsync(PermissionKeys.VendorBankManage); // Swapping adds one too.
        await ChangeAsync(admin, true, PermissionKeys.VehicleView);
        await ChangeAsync(admin, false, PermissionKeys.VehicleView);
        await ShouldRefuseAsync(PermissionKeys.VehicleView); // Activating gives it back.
        await ChangeAsync(admin, false, PermissionKeys.VehicleView, PermissionKeys.VendorBankManage);
        await ShouldRefuseAsync(PermissionKeys.VehicleView, PermissionKeys.VendorBankManage);
        await ChangeAsync(other, true, PermissionKeys.VehicleView, PermissionKeys.VendorBankManage);

        await SendAsync(admin, HttpMethod.Put, $"/api/users/{userId}/roles/{Id(given)}/end",
            new() { ["endNow"] = true, ["rowVersion"] = Version(given) }, HttpStatusCode.OK);
        await ChangeAsync(admin, true, PermissionKeys.VehicleView, PermissionKeys.VendorBankManage, PermissionKeys.AuditView);
    }

    /// <summary>Gives an important role, confirmed by a second admin.</summary>
    private async Task<JsonElement> GiveAsync(HttpClient admin, string path, Dictionary<string, object?> grant)
    {
        var added = await SendAsync(admin, HttpMethod.Post, path, grant, HttpStatusCode.Created);
        added.GetProperty("confirmation").GetString().Should().Be("Waiting");
        await DecideAsync(await AdminAsync(), "Role", Id(added), true, HttpStatusCode.NoContent);
        return (await admin.GetFromJsonAsync<JsonElement>(path)).EnumerateArray().Single(r => Id(r) == Id(added));
    }

    private static async Task<JsonElement?> WaitingAsync(HttpClient admin, string kind, long id)
    {
        var all = (await admin.GetFromJsonAsync<JsonElement>(Confirmations)).EnumerateArray().ToList();
        var found = all.FindIndex(w => w.GetProperty("kind").GetString() == kind && Id(w) == id);
        return found < 0 ? null : all[found];
    }

    private static async Task<JsonElement> DecideAsync(
        HttpClient admin, string kind, long id, bool confirm, HttpStatusCode expected) =>
        await SendAsync(admin, HttpMethod.Post, $"{Confirmations}/{kind}/{id}", new()
        {
            ["confirm"] = confirm, ["rowVersion"] = Version((await WaitingAsync(admin, kind, id))!.Value),
        }, expected);

    private static long Id(JsonElement record) => record.GetProperty("id").GetInt64();

    private static string? Version(JsonElement record) => record.GetProperty("rowVersion").GetString();

    private static IEnumerable<string?> Keys(JsonElement role) =>
        role.GetProperty("permissions").EnumerateArray().Select(p => p.GetString());

    private static async Task<IEnumerable<string?>> PermissionsAsync(HttpClient client) =>
        Keys(await client.GetFromJsonAsync<JsonElement>("/api/auth/session"));

    private static Dictionary<string, object?> RoleInput(params string[] permissions) => new()
    {
        ["name"] = $"Role {SharedApi.NewCode()}", ["permissions"] = permissions, ["isActive"] = true,
    };

    private static Dictionary<string, object?> UserInput(string? email = null) => new()
    {
        ["email"] = email ?? $"{SharedApi.NewCode()}@example.test", ["temporaryPassword"] = SharedApi.Password, ["isActive"] = true,
    };

    private Dictionary<string, object?> RoleGrant(long roleId, DateOnly? from = null, DateOnly? to = null) => new()
    {
        ["roleId"] = roleId, ["scopeType"] = "All", ["validFrom"] = from ?? Today, ["validTo"] = to,
    };

    private static async Task<(long Id, string Email)> CreateUserAsync(HttpClient admin)
    {
        var created = await SendAsync(admin, HttpMethod.Post, "/api/users", UserInput(), HttpStatusCode.Created);
        return (Id(created), created.GetProperty("email").GetString()!);
    }

    private async Task<HttpClient> SignInWithOwnPasswordAsync(string email)
    {
        var client = shared.CreateClient();
        await SharedApi.LoginAsync(client, email);
        (await ChangePasswordAsync(client, SharedApi.Password, NewPassword)).Should().BeNull();
        return client;
    }

    /// <summary>Null when it worked.</summary>
    private static async Task<(string? Code, string? Field)?> ChangePasswordAsync(
        HttpClient client, string currentPassword, string newPassword)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/password", new { currentPassword, newPassword });
        return response.IsSuccessStatusCode ? null : Problem(await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    private async Task<long> RoleIdAsync(string name)
    {
        await using var db = database.CreateContext();
        return await db.Roles.Where(r => r.Name == name).Select(r => r.Id).SingleAsync();
    }

    private async Task<long> CreateBranchAsync()
    {
        await using var db = database.CreateContext();
        var branch = new Branch { Code = SharedApi.NewCode(), Name = "Branch" };
        db.Add(branch);
        await db.SaveChangesAsync();
        return branch.Id;
    }

    private async Task<long> CreateEmployeeAsync()
    {
        await using var db = database.CreateContext();
        var department = new Department { Code = SharedApi.NewCode(), Name = "Department" };
        db.Add(department);
        await db.SaveChangesAsync();
        var employee = new Employee
        {
            EmployeeNo = SharedApi.NewCode(), Name = "Test Driver", JobTitle = "Driver", Mobile = "+966500000000",
            BranchId = await CreateBranchAsync(), DepartmentId = department.Id,
        };
        db.Add(employee);
        await db.SaveChangesAsync();
        return employee.Id;
    }

    private static async Task<JsonElement[]> ItemsAsync(HttpClient client, string path) =>
        [.. (await client.GetFromJsonAsync<JsonElement>(path)).GetProperty("items").EnumerateArray()];

    private static async Task<(string? Code, string? Field)?> RefusedAsync(
        HttpClient client, string path, Dictionary<string, object?> input, HttpMethod? method = null) =>
        Problem(await SendAsync(client, method ?? HttpMethod.Post, path, input, HttpStatusCode.Conflict));

    private static (string? Code, string? Field) Problem(JsonElement problem) => (
        problem.GetProperty("code").GetString(),
        problem.TryGetProperty("field", out var field) ? field.GetString() : null);

    private static async Task<JsonElement> SendAsync(
        HttpClient client, HttpMethod method, string path, Dictionary<string, object?> input, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(input) };
        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(expected, body);
        return body == "" ? default : JsonDocument.Parse(body).RootElement;
    }
}
