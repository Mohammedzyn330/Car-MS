using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Expenses;
using Fems.Domain.Settings;
using Fems.IntegrationTests.Database;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>Expense categories and system settings, through the API (task 1.8).</summary>
[Collection(DatabaseCollection.Name)]
public sealed class CategoryAndSettingTests(TestDatabase database, SharedApi shared) : IClassFixture<SharedApi>
{
    private const string Categories = "/api/expense-categories";
    private const string Settings = "/api/settings";

    private async Task<HttpClient> SignInAsync(ScopeType scope = ScopeType.All, params string[] permissions) =>
        (await shared.SignInWithUserAsync(
            permissions is [] ? [PermissionKeys.AdminCategoriesManage, PermissionKeys.AdminSettingsManage] : permissions,
            scope, null, SharedApi.LongAgo)).Client;

    [Theory]
    [InlineData(Categories, PermissionKeys.AdminCategoriesManage, PermissionKeys.AdminMastersManage)]
    [InlineData("/api/pick-lists/expense-category-groups", PermissionKeys.AdminCategoriesManage, PermissionKeys.AdminSettingsManage)]
    [InlineData(Settings, PermissionKeys.AdminSettingsManage, PermissionKeys.AdminCategoriesManage)]
    public async Task EachEndpoint_NeedsItsPermission(string path, string right, string wrong)
    {
        (await shared.CreateClient().GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await (await SignInAsync(permissions: wrong)).GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await (await SignInAsync(permissions: right)).GetAsync(path)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OnlyAnAdminOfTheWholeCompany_ChangesCategoriesAndSettings()
    {
        var admin = await SignInAsync(ScopeType.Own);

        (await RefusedAsync(admin, Categories, Category())).Code.Should().Be("outside_your_scope");
        (await admin.GetAsync(Settings)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await SendAsync(admin, HttpMethod.Put, $"{Settings}/Vat.Rate", Value("5"), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task NewDatabase_HasTheCategoriesOfTheBrd()
    {
        await using var db = database.CreateContext();
        var all = await db.Set<ExpenseCategory>().Include(c => c.Parent).Where(c => c.CreatedBy == null).ToListAsync();

        all.Where(c => c.ParentId == null).Select(c => c.NameEn).Should().BeEquivalentTo(
            "Fuel and daily operations", "Tires and batteries", "Regular maintenance", "Mechanical repairs",
            "Electrical and AC", "Body and exterior", "Legal and administrative", "Other", "Traffic fines");
        all.Count(c => c.ParentId != null).Should().Be(55);
        all.Where(c => c.IsFine).Select(c => c.NameEn).Should().Equal("Traffic fines");
        all.Where(c => !c.VatApplicableByDefault).Select(c => c.NameEn).Should().BeEquivalentTo(
            "Traffic fines", "Istimara renewal", "Authorized vehicle fees");
        all.Should().OnlyContain(c => c.IsActive && c.PolicyVersion == 1 && c.NameAr != c.NameEn);
    }

    [Fact]
    public async Task Category_CanBeAddedFoundAndSwitchedOff()
    {
        var admin = await SignInAsync();
        var group = await CreateAsync(admin, Category());
        var input = Category(Id(group));
        input["description"] = "  For small vans ";
        input["requiresSupplier"] = true;
        var item = await CreateAsync(admin, input);

        item.GetProperty("description").GetString().Should().Be("For small vans");
        item.GetProperty("parent").GetProperty("nameEn").GetString().Should().Be(Name(group));
        (await NamesAsync(admin, $"{Categories}?search={Name(group)}")).Should().Equal(Name(group), Name(item));
        (await PickAsync(admin, Name(group))).Should().Equal(Name(group));
        (await PickAsync(admin, Name(item))).Should().BeEmpty("it is not a group");

        await ChangeAsync(admin, group, c => c["isActive"] = false);
        (await NamesAsync(admin, $"{Categories}?search={Name(group)}")).Should().BeEmpty("an item needs its group");
        (await NamesAsync(admin, $"{Categories}?search={Name(group)}&includeInactive=true")).Should().HaveCount(2);
        (await PickAsync(admin, Name(group))).Should().BeEmpty();
        var off = await admin.GetFromJsonAsync<JsonElement>($"{Categories}/{Id(item)}");
        (off.GetProperty("isActive").GetBoolean(), off.GetProperty("isGroupActive").GetBoolean()).Should().Be((true, false));
        (await RefusedAsync(admin, Categories, Category(Id(group)))).Should().Be(("unknown_reference", "parentId"));
        await ChangeAsync(admin, item, c => c["requiresSupplier"] = false); // Its own group may stay.
        (await admin.DeleteAsync($"{Categories}/{Id(item)}")).IsSuccessStatusCode.Should().BeFalse();
    }

    [Fact]
    public async Task Category_NameIsUniqueInItsGroup()
    {
        var admin = await SignInAsync();
        var (first, second) = (await CreateAsync(admin, Category()), await CreateAsync(admin, Category()));
        var input = Category(Id(first));
        await CreateAsync(admin, input);

        var sameEnglish = Category(Id(first));
        sameEnglish["nameEn"] = input["nameEn"];
        (await RefusedAsync(admin, Categories, sameEnglish)).Should().Be(("duplicate", "nameEn"));
        input["parentId"] = Id(second);
        await CreateAsync(admin, input);
        var sameGroup = Category();
        sameGroup["nameAr"] = first.GetProperty("nameAr").GetString();
        (await RefusedAsync(admin, Categories, sameGroup)).Should().Be(("duplicate", "nameAr"));
    }

    [Fact]
    public async Task Category_HasOnlyTwoLevels()
    {
        var admin = await SignInAsync();
        var (group, other) = (await CreateAsync(admin, Category()), await CreateAsync(admin, Category()));
        var item = await CreateAsync(admin, Category(Id(group)));

        (await RefusedAsync(admin, Categories, Category(Id(item)))).Should().Be(("only_two_levels", "parentId"));
        foreach (var parent in new[] { Id(other), Id(item) })
        {
            (await RefusedAsync(admin, $"{Categories}/{Id(group)}", Edited(group, c => c["parentId"] = parent), HttpMethod.Put))
                .Should().Be(("only_two_levels", "parentId"));
        }

        await RefusedAsync(admin, $"{Categories}/{Id(other)}", Edited(other, c => c["parentId"] = Id(other)), HttpMethod.Put);
        (await RefusedAsync(admin, Categories, Category(long.MaxValue))).Should().Be(("unknown_reference", "parentId"));
        var moved = await ChangeAsync(admin, item, c => c["parentId"] = Id(other));
        moved.GetProperty("parent").GetProperty("id").GetInt64().Should().Be(Id(other));
    }

    [Fact]
    public async Task Category_EveryRealChange_RaisesThePolicyVersion()
    {
        var admin = await SignInAsync();
        var category = await CreateAsync(admin, Category());
        Policy(category).Should().Be(1);

        category = await ChangeAsync(admin, category, _ => { });
        Policy(category).Should().Be(1, "nothing changed");
        category = await ChangeAsync(admin, category, c => c["vatApplicableByDefault"] = false);
        Policy(category).Should().Be(2);
        var old = category;
        category = await ChangeAsync(admin, category, c => c["nameAr"] = $"اسم {SharedApi.NewCode()}");
        Policy(category).Should().Be(3);
        (await RefusedAsync(admin, $"{Categories}/{Id(old)}", Edited(old, c => c["description"] = "late"), HttpMethod.Put))
            .Code.Should().Be("changed_by_someone_else");
    }

    [Fact]
    public async Task FineGroup_DecidesForItsItems()
    {
        var admin = await SignInAsync();
        var group = await CreateAsync(admin, Category());
        var input = Category(Id(group));
        input["isFine"] = true;
        var item = await CreateAsync(admin, input);
        item.GetProperty("isFine").GetBoolean().Should().BeFalse("an item follows its group");

        await ChangeAsync(admin, group, c => c["isFine"] = true);

        item = await admin.GetFromJsonAsync<JsonElement>($"{Categories}/{Id(item)}");
        item.GetProperty("isFine").GetBoolean().Should().BeTrue();
        Policy(item).Should().Be(2);
    }

    [Fact]
    public async Task Settings_StartWithTheDecisions_AndCanBeChanged()
    {
        await ResetSettingsAsync();
        var admin = await SignInAsync();
        (await SettingsAsync(admin)).Select(s => (Key(s), s.GetProperty("value").GetString())).Should().Equal(
            ("Vat.Rate", "15"), ("Advance.MaxAmount", null), ("Advance.SettlementDays", null),
            ("Advance.RestrictWhenOverdue", "false"), ("Approval.SeparatePayerFromApprover", "true"),
            ("Files.MaxSizeMb", "20"));

        foreach (var (key, typed, saved) in new[]
        {
            ("Vat.Rate", "5.50", "5.5"), ("Advance.MaxAmount", " 2500 ", "2500"), ("Advance.SettlementDays", "14", "14"),
            ("Advance.RestrictWhenOverdue", "true", "true"), ("Approval.SeparatePayerFromApprover", "false", "false"),
        })
        {
            (await SetAsync(admin, key, typed)).GetProperty("value").GetString().Should().Be(saved);
        }

        (await SetAsync(admin, "Advance.MaxAmount", null)).GetProperty("value").ValueKind.Should().Be(JsonValueKind.Null);
        await ResetSettingsAsync();
    }

    [Theory]
    [InlineData("Vat.Rate", "101")]
    [InlineData("Vat.Rate", "-1")]
    [InlineData("Vat.Rate", "15.555")]
    [InlineData("Vat.Rate", "1,5")]
    [InlineData("Vat.Rate", "abc")]
    [InlineData("Vat.Rate", " ")]
    [InlineData("Vat.Rate", null)]
    [InlineData("Advance.MaxAmount", "0")]
    [InlineData("Advance.MaxAmount", "99999999999999999999999999999999")]
    [InlineData("Advance.SettlementDays", "0")]
    [InlineData("Advance.SettlementDays", "2.5")]
    [InlineData("Approval.SeparatePayerFromApprover", "no")]
    [InlineData("Approval.SeparatePayerFromApprover", null)]
    [InlineData("Files.MaxSizeMb", "0")]
    [InlineData("Files.MaxSizeMb", "26")]
    [InlineData("Files.MaxSizeMb", null)]
    public async Task Setting_RefusesAWrongValue(string key, string? value)
    {
        var admin = await SignInAsync();
        var setting = (await SettingsAsync(admin)).Single(s => Key(s) == key);
        (await RefusedAsync(admin, $"{Settings}/{key}", Value(value, setting), HttpMethod.Put))
            .Should().Be(("invalid_setting", "value"));
    }

    [Fact]
    public async Task Setting_UnknownOrChangedMeanwhile_IsRefused()
    {
        var admin = await SignInAsync();
        await SendAsync(admin, HttpMethod.Put, $"{Settings}/Company.Secret", Value("1"), HttpStatusCode.NotFound);
        var old = (await SettingsAsync(admin)).Single(s => Key(s) == "Advance.SettlementDays");
        await SetAsync(admin, "Advance.SettlementDays", "10");
        (await RefusedAsync(admin, $"{Settings}/Advance.SettlementDays", Value("20", old), HttpMethod.Put))
            .Code.Should().Be("changed_by_someone_else");
        (await RefusedAsync(admin, $"{Settings}/Advance.SettlementDays", Value("20"), HttpMethod.Put))
            .Code.Should().Be("changed_by_someone_else");
        await ResetSettingsAsync();
    }

    private async Task ResetSettingsAsync()
    {
        await using var db = database.CreateContext();
        foreach (var definition in Application.Settings.SettingKeys.All)
        {
            await db.Set<SystemSetting>().Where(s => s.Key == definition.Key)
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.Value, definition.StartValue));
        }
    }

    private static Dictionary<string, object?> Category(long? parentId = null)
    {
        var code = SharedApi.NewCode();
        return new()
        {
            ["nameEn"] = $"Category {code}", ["nameAr"] = $"فئة {code}", ["parentId"] = parentId,
            ["vatApplicableByDefault"] = true, ["requiresSupplier"] = false, ["advanceNeedsQuotation"] = false, ["isFine"] = false, ["isActive"] = true,
        };
    }

    private static Dictionary<string, object?> Edited(JsonElement category, Action<Dictionary<string, object?>> change)
    {
        var input = category.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value);
        input["parentId"] = category.GetProperty("parent") is { ValueKind: JsonValueKind.Object } parent ? Id(parent) : null;
        change(input);
        return input;
    }

    private static Dictionary<string, object?> Value(string? value, JsonElement? setting = null) => new()
    {
        ["value"] = value, ["rowVersion"] = setting?.GetProperty("rowVersion").GetString(),
    };

    private static Task<JsonElement> CreateAsync(HttpClient admin, Dictionary<string, object?> input) =>
        SendAsync(admin, HttpMethod.Post, Categories, input, HttpStatusCode.Created);

    private static Task<JsonElement> ChangeAsync(
        HttpClient admin, JsonElement category, Action<Dictionary<string, object?>> change) =>
        SendAsync(admin, HttpMethod.Put, $"{Categories}/{Id(category)}", Edited(category, change), HttpStatusCode.OK);

    private static async Task<JsonElement> SetAsync(HttpClient admin, string key, string? value) => await SendAsync(
        admin, HttpMethod.Put, $"{Settings}/{key}",
        Value(value, (await SettingsAsync(admin)).Single(s => Key(s) == key)), HttpStatusCode.OK);

    private static async Task<JsonElement[]> SettingsAsync(HttpClient admin) =>
        [.. (await admin.GetFromJsonAsync<JsonElement>(Settings)).EnumerateArray()];

    private static async Task<string?[]> NamesAsync(HttpClient client, string path) =>
        [.. (await client.GetFromJsonAsync<JsonElement>(path)).GetProperty("items").EnumerateArray().Select(Name)];

    private static async Task<string?[]> PickAsync(HttpClient client, string? search) =>
        [.. (await client.GetFromJsonAsync<JsonElement>($"/api/pick-lists/expense-category-groups?search={search}")).EnumerateArray().Select(Name)];

    private static long Id(JsonElement record) => record.GetProperty("id").GetInt64();

    private static string? Name(JsonElement record) => record.GetProperty("nameEn").GetString();

    private static string? Key(JsonElement setting) => setting.GetProperty("key").GetString();

    private static int Policy(JsonElement category) => category.GetProperty("policyVersion").GetInt32();

    private static async Task<(string? Code, string? Field)> RefusedAsync(
        HttpClient client, string path, Dictionary<string, object?> input, HttpMethod? method = null)
    {
        var problem = await SendAsync(client, method ?? HttpMethod.Post, path, input, HttpStatusCode.Conflict);
        return (problem.GetProperty("code").GetString(), problem.TryGetProperty("field", out var field) ? field.GetString() : null);
    }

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
