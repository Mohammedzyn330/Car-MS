using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Audit;
using Fems.Domain.Common;
using Fems.Domain.Organization;
using Fems.Infrastructure.Audit;
using Fems.IntegrationTests.Database;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>The audit log (task 1.9): what is written, that it stays, and who may read it.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class AuditTests(TestDatabase database, SharedApi shared) : IClassFixture<SharedApi>
{
    private const string Log = "/api/audit-log";

    private Task<(HttpClient Client, long RoleId, long UserId)> SignInAsync(params string[] permissions) =>
        shared.SignInWithUserAsync(permissions, ScopeType.All, null, SharedApi.LongAgo);

    [Fact]
    public async Task OnlyAReaderOfTheWholeCompany_SeesTheLog()
    {
        (await shared.CreateClient().GetAsync(Log)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var (other, _, _) = await SignInAsync(PermissionKeys.AdminUsersManage);
        (await other.GetAsync(Log)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var own = await shared.SignInWithUserAsync([PermissionKeys.AuditView], ScopeType.Own, null, SharedApi.LongAgo);
        (await own.Client.GetAsync(Log)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var (reader, _, _) = await SignInAsync(PermissionKeys.AuditView);
        (await reader.GetAsync(Log)).StatusCode.Should().Be(HttpStatusCode.OK);
        foreach (var method in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Delete })
        {
            using var request = new HttpRequestMessage(method, Log);
            (await reader.SendAsync(request)).IsSuccessStatusCode.Should().BeFalse();
        }
    }

    [Fact]
    public async Task MasterData_IsLoggedWithWhoWhenOldAndNew()
    {
        var (admin, _, userId) = await SignInAsync(PermissionKeys.AdminMastersManage);
        var code = SharedApi.NewCode();
        var branch = await SendAsync(admin, HttpMethod.Post, "/api/branches",
            new { code, name = "Riyadh الرياض", phone = "0110000000", isActive = true });
        var id = branch.GetProperty("id").GetInt64();
        await SendAsync(admin, HttpMethod.Put, $"/api/branches/{id}",
            new { code, name = "Jeddah", isActive = true, rowVersion = branch.GetProperty("rowVersion").GetString() });

        var rows = await RowsAsync("Branch", id);

        rows.Should().HaveCount(2).And.OnlyContain(r => r.UserId == userId && r.CorrelationId != null);
        rows[0].Action.Should().Be(AuditAction.Added);
        rows[0].EntityName.Should().Be($"Riyadh الرياض · {code}");
        rows[0].At.Should().BeCloseTo(shared.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMinutes(1));
        rows[0].OldValues.Should().BeNull();
        Values(rows[0].NewValues).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["Code"] = code, ["Name"] = "Riyadh الرياض", ["Phone"] = "0110000000", ["IsActive"] = "true",
        });
        rows[1].Action.Should().Be(AuditAction.Changed);
        Values(rows[1].OldValues).Should().BeEquivalentTo(
            new Dictionary<string, string> { ["Name"] = "Riyadh الرياض", ["Phone"] = "0110000000" });
        Values(rows[1].NewValues).Should().BeEquivalentTo(new Dictionary<string, string> { ["Name"] = "Jeddah" });
    }

    [Fact]
    public async Task ALinkToAnotherRecord_IsLoggedByItsName()
    {
        var (admin, _, _) = await SignInAsync(PermissionKeys.AdminMastersManage);
        var code = SharedApi.NewCode();
        var branch = await SendAsync(admin, HttpMethod.Post, "/api/branches", new { code, name = "Dammam", isActive = true });
        var department = await SendAsync(admin, HttpMethod.Post, "/api/departments",
            new { code, name = "Transport", branchId = branch.GetProperty("id").GetInt64(), isActive = true });

        var row = (await RowsAsync("Department", department.GetProperty("id").GetInt64())).Single();

        Values(row.NewValues)["BranchId"].Should().Be($"Dammam · {code}");
    }

    [Fact]
    public async Task ARefusedChange_IsNotLogged_AndASaveWithoutChangesNeither()
    {
        var (admin, _, userId) = await SignInAsync(PermissionKeys.AdminMastersManage);
        var input = new { code = SharedApi.NewCode(), name = "Once", isActive = true };
        var branch = await SendAsync(admin, HttpMethod.Post, "/api/branches", input);
        (await admin.PostAsJsonAsync("/api/branches", input)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        await SendAsync(admin, HttpMethod.Put, $"/api/branches/{branch.GetProperty("id")}",
            new { input.code, input.name, input.isActive, rowVersion = branch.GetProperty("rowVersion").GetString() });

        await using var db = database.CreateContext();
        (await db.Set<AuditLog>().CountAsync(l => l.UserId == userId && l.EntityType == "Branch")).Should().Be(1);
    }

    [Fact]
    public async Task WhenTheLogCannotBeWritten_TheChangeIsNotSavedEither()
    {
        var code = SharedApi.NewCode();
        await using var db = database.CreateContext();
        await using (await db.Database.BeginTransactionAsync())
        {
            // Inside a transaction that is undone, so no other test sees the constraint.
            await db.Database.ExecuteSqlRawAsync(
                "ALTER TABLE AuditLogs WITH NOCHECK ADD CONSTRAINT CK_Test_Refuse CHECK (EntityType <> 'Branch')");
            db.Add(new Branch { Code = code, Name = "Lost" });
            var save = () => db.SaveChangesAsync();
            await save.Should().ThrowAsync<DbUpdateException>();
        }

        // The same without a transaction of the caller.
        await using var second = database.CreateContext();
        await second.Database.ExecuteSqlRawAsync(
            "ALTER TABLE AuditLogs WITH NOCHECK ADD CONSTRAINT CK_Test_Refuse CHECK (EntityType <> 'Branch')");
        try
        {
            second.Add(new Branch { Code = code, Name = "Lost" });
            var save = () => second.SaveChangesAsync();
            await save.Should().ThrowAsync<DbUpdateException>();
            second.Database.CurrentTransaction.Should().BeNull();
        }
        finally
        {
            await second.Database.ExecuteSqlRawAsync("ALTER TABLE AuditLogs DROP CONSTRAINT CK_Test_Refuse");
        }

        await using var check = database.CreateContext();
        (await check.Set<Branch>().AnyAsync(b => b.Code == code)).Should().BeFalse();
    }

    [Fact]
    public async Task Logins_AreLogged_WithTheReasonOfAFailure()
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        await shared.CreateUserAsync(email);
        var client = shared.CreateClient();
        await SharedApi.LoginAsync(client, email, SharedApi.WrongPassword);
        await SharedApi.LoginAsync(client, email);
        await client.PostAsync("/api/auth/logout", null);
        await SetActiveAsync(email, false);
        await SharedApi.LoginAsync(client, email);

        await using var db = database.CreateContext();
        var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        var rows = await db.Set<AuditLog>().Where(l => l.EntityName == email && l.Action != AuditAction.Added)
            .OrderBy(l => l.Id).ToListAsync();

        rows.Select(r => (r.Action, r.UserId, Values(r.NewValues).GetValueOrDefault("Reason"))).Should().Equal(
            (AuditAction.SignInFailed, null, "WrongPassword"),
            (AuditAction.SignedIn, userId, null),
            (AuditAction.SignedOut, userId, null),
            (AuditAction.SignInFailed, null, "Inactive"));
        rows.Should().OnlyContain(r => r.EntityId == userId && r.EntityType == "User");
    }

    [Fact]
    public async Task TooManyWrongPasswords_AreLogged()
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        await shared.CreateUserAsync(email);
        var client = shared.CreateClient();
        HttpStatusCode answer;
        var tries = 0;
        do answer = (await SharedApi.LoginAsync(client, email, SharedApi.WrongPassword)).StatusCode;
        while (answer == HttpStatusCode.Unauthorized && ++tries < 20);
        await SharedApi.LoginAsync(client, email);

        await using var db = database.CreateContext();
        var reasons = (await db.Set<AuditLog>().Where(l => l.EntityName == email && l.Action == AuditAction.SignInFailed)
            .OrderBy(l => l.Id).ToListAsync()).Select(r => Values(r.NewValues)["Reason"]).ToList();
        reasons.Should().HaveCount(tries + 2).And.EndWith(["TooManyTries", "Locked"]);
    }

    [Fact]
    public async Task UnknownEmail_IsLogged_ButNotAPasswordInTheWrongBox()
    {
        var client = shared.CreateClient();
        var email = $"{Guid.NewGuid():N}@example.test";
        await using var db = database.CreateContext();
        var last = await db.Set<AuditLog>().MaxAsync(l => l.Id);

        await SharedApi.LoginAsync(client, email, "x");
        await SharedApi.LoginAsync(client, "My-P@ssw0rd1", "x");

        var rows = await db.Set<AuditLog>().Where(l => l.Id > last).OrderBy(l => l.Id).ToListAsync();
        rows.Select(r => (r.Action, r.EntityId, r.EntityName, Values(r.NewValues)["Reason"])).Should().Equal(
            (AuditAction.SignInFailed, null, email, "UnknownEmail"),
            (AuditAction.SignInFailed, null, null, "UnknownEmail"));
    }

    [Fact]
    public async Task RolesAndPermissions_AreLoggedByName()
    {
        var (admin, _, _) = await SignInAsync(PermissionKeys.AdminUsersManage, PermissionKeys.AdminRolesManage);
        var name = $"Role {SharedApi.NewCode()}";
        var role = await SendAsync(admin, HttpMethod.Post, "/api/roles",
            new { name, permissions = new[] { "vehicle.view", "audit.view" }, isActive = true });
        var roleId = role.GetProperty("id").GetInt64();
        await SendAsync(admin, HttpMethod.Put, $"/api/roles/{roleId}", new
        {
            name, permissions = new[] { "vehicle.view", "report.view" }, isActive = true,
            rowVersion = role.GetProperty("rowVersion").GetString(),
        });

        var rows = await RowsAsync("Role", roleId);
        Values(rows[0].NewValues)["PermissionsAdded"].Should().Be("audit.view, vehicle.view");
        Values(rows[1].OldValues).Should().BeEquivalentTo(new Dictionary<string, string> { ["PermissionsRemoved"] = "audit.view" });
        Values(rows[1].NewValues).Should().BeEquivalentTo(new Dictionary<string, string> { ["PermissionsAdded"] = "report.view" });

        var email = $"{Guid.NewGuid():N}@example.test";
        await shared.CreateUserAsync(email);
        await using var db = database.CreateContext();
        var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        var grant = await SendAsync(admin, HttpMethod.Post, $"/api/users/{userId}/roles",
            new { roleId, scopeType = "All", validFrom = "2100-01-01" });

        var row = (await RowsAsync("UserRoleAssignment", grant.GetProperty("id").GetInt64())).Single();
        row.EntityName.Should().Be($"{email} · {name}");
        Values(row.NewValues).Should().Contain("ValidFrom", "2100-01-01").And.Contain("ScopeType", "All");
    }

    [Fact]
    public async Task Secrets_AreNeverInTheLog()
    {
        const string oldIban = "SA0380000000608010167519", newIban = "SA4420000001234567891234";
        var (admin, _, _) = await SignInAsync(
            PermissionKeys.AdminUsersManage, PermissionKeys.AdminMastersManage, PermissionKeys.VendorBankManage);
        var vendor = await SendAsync(admin, HttpMethod.Post, "/api/vendors",
            new { code = SharedApi.NewCode(), name = "Workshop", type = "Workshop", isActive = true });
        var path = $"/api/vendors/{vendor.GetProperty("id")}/bank";
        var bank = await SendAsync(admin, HttpMethod.Put, path,
            new { bankName = "Secret Bank", accountName = "Secret Holder", iban = oldIban });
        await SendAsync(admin, HttpMethod.Put, path, new
        {
            bankName = "Other Bank", accountName = "Secret Holder", iban = newIban,
            rowVersion = bank.GetProperty("rowVersion").GetString(),
        });
        var email = $"{Guid.NewGuid():N}@example.test";
        await SendAsync(admin, HttpMethod.Post, "/api/users",
            new { email, isActive = true, temporaryPassword = "Temp-pass-77" });

        await using var db = database.CreateContext();
        var last = await db.Set<AuditLog>().Where(l => l.EntityType == "VendorBankDetails").OrderBy(l => l.Id)
            .Where(l => l.EntityName!.StartsWith("Workshop · ")).ToListAsync();
        Values(last[^1].OldValues).Should().BeEquivalentTo(
            new Dictionary<string, string> { ["BankName"] = "***", ["Iban"] = "***7519" });
        Values(last[^1].NewValues).Should().BeEquivalentTo(
            new Dictionary<string, string> { ["BankName"] = "***", ["Iban"] = "***1234" });
        var hash = await db.Users.Where(u => u.Email == email).Select(u => u.PasswordHash).SingleAsync();
        var everything = string.Join("\n", (await db.Set<AuditLog>().ToListAsync())
            .Select(l => l.EntityName + l.OldValues + l.NewValues));
        everything.Should().NotContain(oldIban).And.NotContain(newIban).And.NotContain("Secret Bank")
            .And.NotContain("Secret Holder").And.NotContain("Temp-pass-77").And.NotContain(hash)
            .And.NotContain(SharedApi.Password).And.NotContain(SharedApi.WrongPassword);
        var user = await db.Set<AuditLog>().SingleAsync(l => l.EntityName == email && l.Action == AuditAction.Added);
        Values(user.NewValues)["PasswordHash"].Should().Be("***");
    }

    [Theory]
    [InlineData("UPDATE AuditLogs SET EntityName = 'x'")]
    [InlineData("DELETE FROM AuditLogs")]
    public async Task TheDatabase_RefusesToChangeTheLog(string sql)
    {
        await using var db = database.CreateContext();
        var before = await db.Set<AuditLog>().CountAsync();

        var asOwner = () => db.Database.ExecuteSqlRawAsync(sql);
        (await asOwner.Should().ThrowAsync<SqlException>()).Which.Number.Should().Be(51000);

        // The account of the live program does not even have the right.
        var name = $"audit_{SharedApi.NewCode()}";
        // Without pooling, because a connection that became another user must not be used again.
        await using var connection = new SqlConnection(
            new SqlConnectionStringBuilder(database.ConnectionString) { Pooling = false }.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            CREATE USER {name} WITHOUT LOGIN;
            ALTER ROLE fems_app ADD MEMBER {name};
            EXECUTE AS USER = '{name}';
            SELECT TOP 1 Id FROM AuditLogs;
            INSERT INTO AuditLogs (At, Action, EntityType, EntityName) VALUES (SYSUTCDATETIME(), 'Changed', 'Test', '{name}');
            {sql};
            """;
        var asProgram = () => command.ExecuteNonQueryAsync();
        var refused = await asProgram.Should().ThrowAsync<SqlException>();
        refused.Which.Number.Should().Be(229);
        (await db.Set<AuditLog>().CountAsync()).Should().Be(before + 1, "adding is allowed");
    }

    [Fact]
    public async Task TheLog_CanBeSearchedAndFiltered()
    {
        var (admin, _, _) = await SignInAsync(PermissionKeys.AdminMastersManage, PermissionKeys.AuditView);
        var code = SharedApi.NewCode();
        var branch = await SendAsync(admin, HttpMethod.Post, "/api/branches", new { code, name = "Find me", isActive = true });
        await SendAsync(admin, HttpMethod.Put, $"/api/branches/{branch.GetProperty("id")}",
            new { code, name = "Found", isActive = true, rowVersion = branch.GetProperty("rowVersion").GetString() });
        var today = DateOnly.FromDateTime(shared.Clock.GetUtcNow().UtcDateTime.AddHours(3)); // Riyadh
        async Task<string?[]> ActionsAsync(string filter) =>
            [.. (await admin.GetFromJsonAsync<JsonElement>($"{Log}?search={code}{filter}")).GetProperty("items")
                .EnumerateArray().Select(r => r.GetProperty("action").GetString())];

        (await ActionsAsync("")).Should().Equal("Changed", "Added");
        (await ActionsAsync("&action=Added")).Should().Equal("Added");
        (await ActionsAsync("&entityType=Vendor")).Should().BeEmpty();
        (await ActionsAsync($"&from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}")).Should().HaveCount(2);
        (await ActionsAsync($"&to={today.AddDays(-1):yyyy-MM-dd}")).Should().BeEmpty();
        (await ActionsAsync($"&from={today.AddDays(1):yyyy-MM-dd}")).Should().BeEmpty();
        (await ActionsAsync("&page=2&pageSize=1")).Should().Equal("Added");
        (await ActionsAsync("&to=9999-12-31")).Should().HaveCount(2);
        (await admin.GetAsync($"{Log}?action=Nonsense")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task EveryTableAndField_HasANameInTheLogAndOnTheScreen()
    {
        await using var db = database.CreateContext();
        var types = db.Model.GetEntityTypes().Where(t => t.ClrType.IsAssignableTo(typeof(Entity))
            && !AuditCatalog.LoggedElsewhere.Contains(t.ClrType)).ToList();
        types.Select(t => t.ClrType).Should().BeEquivalentTo(AuditCatalog.Names.Keys);

        var fields = types.SelectMany(t => t.GetProperties()).Select(p => p.Name).Where(AuditCatalog.IsLogged)
            .Concat(["PermissionsAdded", "PermissionsRemoved", "Reason"]).Distinct().ToList();
        foreach (var language in new[] { "en", "ar" })
        {
            var texts = JsonDocument.Parse(await File.ReadAllTextAsync(TextFile(language))).RootElement.GetProperty("audit");
            Names(texts.GetProperty("record")).Should().BeEquivalentTo(types.Select(t => t.ClrType.Name));
            Names(texts.GetProperty("fields")).Should().BeEquivalentTo(fields);
            Names(texts.GetProperty("action")).Should().BeEquivalentTo(Enum.GetNames<AuditAction>());
        }
    }

    private static IEnumerable<string> Names(JsonElement texts) => texts.EnumerateObject().Select(p => p.Name);

    private static string TextFile(string language, [CallerFilePath] string thisFile = "") => Path.Combine(
        Path.GetDirectoryName(thisFile)!, "..", "..", "..", "frontend", "src", "i18n", $"{language}.json");

    private async Task SetActiveAsync(string email, bool isActive)
    {
        await using var db = database.CreateContext();
        await db.Users.Where(u => u.Email == email).ExecuteUpdateAsync(set => set.SetProperty(u => u.IsActive, isActive));
    }

    private async Task<List<AuditLog>> RowsAsync(string type, long id)
    {
        await using var db = database.CreateContext();
        return await db.Set<AuditLog>().Where(l => l.EntityType == type && l.EntityId == id).OrderBy(l => l.Id).ToListAsync();
    }

    private static Dictionary<string, string> Values(string? json) =>
        json is null ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(json)!;

    private static async Task<JsonElement> SendAsync(HttpClient client, HttpMethod method, string path, object input)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(input) };
        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.Should().BeTrue(body);
        return JsonDocument.Parse(body).RootElement;
    }
}
