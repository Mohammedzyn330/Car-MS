using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Api.Commands;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Audit;
using Fems.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>A second admin confirms important roles and new passwords (task 2.10, decision Q47).</summary>
public sealed partial class AccessAdminTests
{
    private const string Confirmations = "/api/access-confirmations";
    private const string ResetPassword = "Temporary-pass4";

    [Fact]
    public async Task ImportantRole_GivesNothing_UntilAnotherAdminConfirmsIt()
    {
        var (admin, _, adminId) = await FullAdminAsync();
        var second = await AdminAsync();
        var user = await CreateUserAsync(admin);
        var path = $"/api/users/{user.Id}/roles";

        var added = await SendAsync(
            admin, HttpMethod.Post, path, RoleGrant(await RoleIdAsync("Admin")), HttpStatusCode.Created);

        added.GetProperty("confirmation").GetString().Should().Be("Waiting");
        var client = await SignInWithOwnPasswordAsync(user.Email);
        (await PermissionsAsync(client)).Should().BeEmpty();
        (await client.GetFromJsonAsync<JsonElement>("/api/auth/session")).GetProperty("roles").GetArrayLength().Should().Be(0);
        (await client.GetAsync(Confirmations)).StatusCode.Should().Be(HttpStatusCode.Forbidden, "it cannot confirm itself");
        (await admin.GetFromJsonAsync<JsonElement>($"/api/users/{user.Id}")).GetProperty("roles").GetArrayLength().Should().Be(0);

        var mine = (await WaitingAsync(admin, "Role", Id(added)))!.Value;
        (mine.GetProperty("isMine").GetBoolean(), mine.GetProperty("mayConfirm").GetBoolean()).Should().Be((true, false));
        Problem(await DecideAsync(admin, "Role", Id(added), true, HttpStatusCode.Conflict)).Code.Should().Be("other_admin_needed");

        var waiting = (await WaitingAsync(second, "Role", Id(added)))!.Value;
        waiting.GetProperty("mayConfirm").GetBoolean().Should().BeTrue();
        (waiting.GetProperty("user").GetString(), waiting.GetProperty("role").GetString()).Should().Be((user.Email, "Admin"));
        waiting.GetProperty("askedBy").GetString().Should().Be(await EmailAsync(adminId));
        await DecideAsync(second, "Role", Id(added), true, HttpStatusCode.NoContent);

        (await PermissionsAsync(client)).Should().Contain(PermissionKeys.AdminUsersManage);
        (await WaitingAsync(second, "Role", Id(added))).Should().BeNull();
        Problem(await SendAsync(second, HttpMethod.Post, $"{Confirmations}/Role/{Id(added)}",
            new() { ["confirm"] = false, ["rowVersion"] = Version(waiting) }, HttpStatusCode.Conflict))
            .Code.Should().Be("access_already_decided");
    }

    [Theory] // Decision Q47: to approve, pay or administer.
    [InlineData(PermissionKeys.ExpenseApprove, true)]
    [InlineData(PermissionKeys.FinancePaymentRecord, true)]
    [InlineData(PermissionKeys.VendorBankManage, true)]
    [InlineData(PermissionKeys.AdminSettingsManage, true)]
    [InlineData(PermissionKeys.ExpenseCreate, false)]
    [InlineData(PermissionKeys.ReportView, false)]
    public async Task OnlyARoleThatCanDoHarm_Waits(string permission, bool waits)
    {
        var admin = await AdminAsync();
        var role = await SendAsync(admin, HttpMethod.Post, "/api/roles", RoleInput(permission), HttpStatusCode.Created);
        var user = await CreateUserAsync(admin);

        var added = await SendAsync(
            admin, HttpMethod.Post, $"/api/users/{user.Id}/roles", RoleGrant(Id(role)), HttpStatusCode.Created);

        added.GetProperty("confirmation").GetString().Should().Be(waits ? "Waiting" : null);
        (await PermissionsAsync(await SignInWithOwnPasswordAsync(user.Email))).Contains(permission).Should().Be(!waits);
    }

    [Fact]
    public void EveryAdministrationPermission_IsImportant() =>
        PermissionKeys.Important.Should().OnlyHaveUniqueItems()
            .And.BeSubsetOf(PermissionKeys.All.Select(p => p.Key))
            .And.Contain(PermissionKeys.All.Select(p => p.Key).Where(k => k.StartsWith("admin.")));

    [Fact]
    public async Task PersonWhoGetsTheRole_CannotConfirmIt_AlsoAsAnAdmin()
    {
        var (person, _, personId) = await FullAdminAsync();
        var added = await SendAsync(await AdminAsync(), HttpMethod.Post, $"/api/users/{personId}/roles",
            RoleGrant(await RoleIdAsync("Finance Manager")), HttpStatusCode.Created);

        Problem(await DecideAsync(person, "Role", Id(added), true, HttpStatusCode.Conflict)).Code.Should().Be("other_admin_needed");

        (await PermissionsAsync(person)).Should().NotContain(PermissionKeys.ExpenseApprove);
    }

    [Fact]
    public async Task RefusedRole_NeverWorks_AndStaysInTheHistory()
    {
        var admin = await AdminAsync();
        var user = await CreateUserAsync(admin);
        var path = $"/api/users/{user.Id}/roles";
        var added = await SendAsync(
            admin, HttpMethod.Post, path, RoleGrant(await RoleIdAsync("Accountant")), HttpStatusCode.Created);

        await DecideAsync(await AdminAsync(), "Role", Id(added), false, HttpStatusCode.NoContent);

        var refused = (await admin.GetFromJsonAsync<JsonElement>(path)).EnumerateArray().Single();
        (refused.GetProperty("status").GetString(), refused.GetProperty("confirmation").GetString())
            .Should().Be(("Ended", "Refused"));
        (await PermissionsAsync(await SignInWithOwnPasswordAsync(user.Email))).Should().BeEmpty();
        // It can be asked again, and the one who asked can take it back.
        var again = await SendAsync(
            admin, HttpMethod.Post, path, RoleGrant(await RoleIdAsync("Accountant")), HttpStatusCode.Created);
        await DecideAsync(admin, "Role", Id(again), false, HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task WaitingAdmin_DoesNotCountAsTheLastAdmin()
    {
        await using (var db = database.CreateContext())
        {
            await db.Users.ExecuteUpdateAsync(set => set.SetProperty(u => u.IsActive, false)); // Admins of other tests.
        }

        var (admin, _, adminId) = await FullAdminAsync();
        var user = await CreateUserAsync(admin);
        await SendAsync(admin, HttpMethod.Post, $"/api/users/{user.Id}/roles",
            RoleGrant(await RoleIdAsync("Admin")), HttpStatusCode.Created);
        var own = (await admin.GetFromJsonAsync<JsonElement>($"/api/users/{adminId}/roles"))[0];

        (await RefusedAsync(admin, $"/api/users/{adminId}/roles/{Id(own)}/end",
            new() { ["endNow"] = true, ["rowVersion"] = Version(own) }, HttpMethod.Put))!.Value.Code.Should().Be("last_admin");
    }

    [Fact]
    public async Task NewPassword_OfAnImportantUser_WorksOnlyAfterTheSecondAdmin()
    {
        var (admin, second) = (await AdminAsync(), await AdminAsync());
        var (person, _, personId) = await FullAdminAsync();
        var email = await EmailAsync(personId);

        var asked = await ResetAsync(admin, personId, email);

        asked.GetProperty("passwordWaiting").GetBoolean().Should().BeTrue();
        asked.GetProperty("mustChangePassword").GetBoolean().Should().BeFalse();
        (await person.GetAsync("/api/auth/session")).StatusCode.Should().Be(HttpStatusCode.OK, "nothing changed yet");
        (await SharedApi.LoginAsync(shared.CreateClient(), email, ResetPassword)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        Problem(await DecideAsync(admin, "Password", personId, true, HttpStatusCode.Conflict)).Code.Should().Be("other_admin_needed");
        Problem(await DecideAsync(person, "Password", personId, true, HttpStatusCode.Conflict)).Code.Should().Be("other_admin_needed");

        await DecideAsync(second, "Password", personId, true, HttpStatusCode.NoContent);

        (await person.GetAsync("/api/auth/session")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SharedApi.LoginAsync(shared.CreateClient(), email)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var login = await SharedApi.LoginAsync(shared.CreateClient(), email, ResetPassword);
        (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("mustChangePassword").GetBoolean().Should().BeTrue();
        await using var db = database.CreateContext();
        var log = await db.Set<AuditLog>().Where(l => l.EntityType == nameof(User) && l.EntityId == personId)
            .Select(l => l.OldValues + l.NewValues).ToListAsync();
        log.Should().Contain(l => l!.Contains(nameof(User.PendingPasswordHash)) && l.Contains("***"));
        log.Should().NotContain(l => l!.Contains("AQAAAA"), "a password hash never belongs in the log");
    }

    [Fact]
    public async Task NewPassword_ThatIsRefusedOrNoLongerNeeded_IsForgotten()
    {
        var (admin, second) = (await AdminAsync(), await AdminAsync());
        var (person, _, personId) = await FullAdminAsync();
        var email = await EmailAsync(personId);

        await ResetAsync(admin, personId, email);
        await DecideAsync(second, "Password", personId, false, HttpStatusCode.NoContent);
        (await SharedApi.LoginAsync(shared.CreateClient(), email, ResetPassword)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        await ResetAsync(admin, personId, email);
        (await ChangePasswordAsync(person, SharedApi.Password, NewPassword)).Should().BeNull();
        (await WaitingAsync(second, "Password", personId)).Should().BeNull();
        (await SharedApi.LoginAsync(shared.CreateClient(), email, NewPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task NewPassword_AlsoWaits_WhileTheRoleItselfWaits()
    {
        var admin = await AdminAsync();
        var user = await CreateUserAsync(admin);
        await SendAsync(admin, HttpMethod.Post, $"/api/users/{user.Id}/roles",
            RoleGrant(await RoleIdAsync("Finance Manager"), Today.AddDays(2)), HttpStatusCode.Created);

        (await ResetAsync(admin, user.Id, user.Email)).GetProperty("passwordWaiting").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task ServerCommand_ConfirmsEverythingOfAUser_AndIsLogged()
    {
        var admin = await AdminAsync();
        var user = await CreateUserAsync(admin);
        var added = await SendAsync(admin, HttpMethod.Post, $"/api/users/{user.Id}/roles",
            RoleGrant(await RoleIdAsync("Admin")), HttpStatusCode.Created);
        await ResetAsync(admin, user.Id, user.Email);

        (await ConfirmAccessCommand.RunAsync(shared.Api.Services, "nobody@example.test")).Should().Be(1);
        (await ConfirmAccessCommand.RunAsync(shared.Api.Services, user.Email)).Should().Be(0);
        (await ConfirmAccessCommand.RunAsync(shared.Api.Services, user.Email)).Should().Be(1, "nothing waits any more");

        var client = shared.CreateClient();
        (await SharedApi.LoginAsync(client, user.Email, ResetPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await ChangePasswordAsync(client, ResetPassword, NewPassword)).Should().BeNull();
        (await PermissionsAsync(client)).Should().Contain(PermissionKeys.AdminUsersManage);
        await using var db = database.CreateContext();
        (await db.Set<AuditLog>().CountAsync(l => l.EntityType == nameof(UserRoleAssignment) && l.EntityId == Id(added)
            && l.Action == AuditAction.Changed && l.UserId == null)).Should().Be(1);
    }

    [Fact]
    public async Task AdminOfOneBranch_CannotSeeOrConfirmWhatWaits()
    {
        var branchAdmin = await AdminAsync(ScopeType.Branch, await CreateBranchAsync());

        (await branchAdmin.GetAsync(Confirmations)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await SendAsync(branchAdmin, HttpMethod.Post, $"{Confirmations}/Role/1",
            new() { ["confirm"] = true, ["rowVersion"] = "AAAAAAAAB9E=" }, HttpStatusCode.Forbidden);
    }

    private Task<(HttpClient Client, long RoleId, long UserId)> FullAdminAsync() => shared.SignInWithUserAsync(
        [PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage], ScopeType.All, null, SharedApi.LongAgo);

    private async Task<string> EmailAsync(long userId)
    {
        await using var db = database.CreateContext();
        return await db.Users.Where(u => u.Id == userId).Select(u => u.Email).SingleAsync();
    }

    private static async Task<JsonElement> ResetAsync(HttpClient admin, long userId, string email)
    {
        var input = UserInput(email);
        input["temporaryPassword"] = ResetPassword;
        input["rowVersion"] = Version(await admin.GetFromJsonAsync<JsonElement>($"/api/users/{userId}"));
        return await SendAsync(admin, HttpMethod.Put, $"/api/users/{userId}", input, HttpStatusCode.OK);
    }
}
