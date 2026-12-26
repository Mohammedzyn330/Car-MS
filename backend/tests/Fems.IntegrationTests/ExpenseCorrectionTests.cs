using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.Domain.Expenses;
using Fems.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>The employee corrects or answers, and the locked rules around it (tasks 3.4 and 3.5).</summary>
public sealed partial class ExpenseRequestTests
{
    [Fact]
    public async Task Correction_WithoutAMaterialChange_GoesOnWhereItWasSentBack()
    {
        var (person, id, manager, finance) = await SentBackByFinanceAsync();
        var before = await OwnAsync(person, id);

        var sent = await CorrectAsync(person, id, input => input["remarks"] = "Clearer words");

        sent.GetProperty("status").GetString().Should().Be("Resubmitted");
        sent.GetProperty("requestNo").GetString().Should().Be(before.GetProperty("requestNo").GetString());
        sent.GetProperty("currentVersion").GetInt32().Should().Be(2);
        (await RouteAsync(id, 2)).Select(s => s.State).Should().Equal(
            ApprovalStepState.Approved, ApprovalStepState.Active);
        (await ViewAsync(manager, id)).GetProperty("stepId").ValueKind.Should().Be(JsonValueKind.Null);
        (await DecidedAsync(finance, id, "Approve")).GetProperty("status").GetString().Should().Be("Approved");

        await using var db = database.CreateContext();
        (await db.Set<ApprovalHistory>().Where(h => h.RequestId == id).OrderBy(h => h.Id).Select(h => h.Action)
            .ToListAsync()).Should().Equal(ApprovalAction.Approve, ApprovalAction.RequestCorrection,
            ApprovalAction.Resubmit, ApprovalAction.Approve);
    }

    [Theory]
    [InlineData("amount")]
    [InlineData("vehicle")]
    [InlineData("category")]
    public async Task Correction_WithAMaterialChange_StartsAgainAtStepOne(string what)
    {
        var (person, id, manager, finance) = await SentBackByFinanceAsync();
        await using var db = database.CreateContext();
        var vehicleId = await SecondVehicleAsync(person);
        var categoryId = await db.Set<ExpenseCategory>().Where(c => c.Id != person.CategoryId && !c.RequiresSupplier
                && !c.IsFine && c.IsActive && !db.Set<ExpenseCategory>().Any(child => child.ParentId == c.Id))
            .Select(c => c.Id).FirstAsync();

        await CorrectAsync(person, id, input =>
        {
            if (what == "amount") input["totalAmount"] = 500.02m;
            if (what == "vehicle") input["vehicleId"] = vehicleId;
            if (what == "category") input["categoryId"] = categoryId;
        });

        (await RouteAsync(id, 2)).Select(s => s.State).Should().Equal(
            ApprovalStepState.Active, ApprovalStepState.Waiting);
        (await ViewAsync(finance, id)).GetProperty("stepId").ValueKind.Should().Be(JsonValueKind.Null);
        // A decision about the version that was sent before does not count for the new one.
        (await RefusedAsync(await DecideAsync(manager, id, (await RouteAsync(id))[0].Id, "Approve"))).Code
            .Should().Be("not_waiting_for_you");
        (await DecidedAsync(manager, id, "Approve")).GetProperty("status").GetString().Should().Be("PendingApproval");
        (await DecidedAsync(finance, id, "Approve")).GetProperty("status").GetString().Should().Be("Approved");
    }

    [Fact]
    public async Task Correction_ToAHigherAmount_AddsTheApproversOfThatAmount()
    {
        var person = await CreatePersonAsync();
        var financeId = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        var manager = await SignInAsync(person.ManagerUserId);
        var id = await SendAsync(person, 100m);
        (await RouteAsync(id)).Should().ContainSingle();
        await DecidedAsync(manager, id, "RequestCorrection", "The amount is wrong");

        await CorrectAsync(person, id, input => input["totalAmount"] = 500.01m);

        var steps = await RouteAsync(id, 2);
        steps.Should().HaveCount(2);
        steps[1].Approvers.Should().ContainSingle(a => a.UserId == financeId);
    }

    [Fact]
    public async Task EarlierVersions_AreKept_AndOnlyForTheEmployee()
    {
        var (person, id, _, _) = await SentBackByFinanceAsync();
        (await VersionsAsync()).Should().BeEmpty();

        await CorrectAsync(person, id, input => input["totalAmount"] = 700m);

        var earlier = (await VersionsAsync()).Should().ContainSingle().Subject;
        earlier.GetProperty("versionNo").GetInt32().Should().Be(1);
        earlier.GetProperty("totalAmount").GetDecimal().Should().Be(500.01m);
        (await OwnAsync(person, id)).GetProperty("totalAmount").GetDecimal().Should().Be(700m);
        var other = await CreatePersonAsync();
        (await other.Client.GetAsync($"{Url}/{id}/versions")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        async Task<List<JsonElement>> VersionsAsync() =>
            (await person.Client.GetFromJsonAsync<List<JsonElement>>($"{Url}/{id}/versions"))!;
    }

    [Fact]
    public async Task RequestToCorrect_CannotBeDeletedOrDecided_AndMustStillBeComplete()
    {
        var (person, id, _, finance) = await SentBackByFinanceAsync();
        var own = await OwnAsync(person, id);
        (await RefusedAsync(await person.Client.PostAsJsonAsync(
            $"{Url}/{id}/delete", new { rowVersion = Version(own) }))).Code.Should().Be("not_draft");
        (await RefusedAsync(await DecideAsync(finance, id, (await RouteAsync(id))[1].Id, "Approve"))).Code
            .Should().Be("not_waiting_for_you");

        var receipt = own.GetProperty("attachments")[0].GetProperty("id").GetInt64();
        await using (var db = database.CreateContext())
        {
            await db.Set<ExpenseAttachment>().Where(a => a.Id == receipt)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.RemovedAt, DateTime.UtcNow));
        }

        (await RefusedAsync(await SubmitAsync(person, id, own))).Should().Be(("invoice_needed", "invoice"));
        (await OwnAsync(person, id)).GetProperty("status").GetString().Should().Be("CorrectionRequired");
    }

    [Fact]
    public async Task Question_IsAnsweredOnce_WithTextAndAFile_AndTheApproverGoesOn()
    {
        var person = await CreatePersonAsync();
        var manager = await SignInAsync(person.ManagerUserId);
        var id = await SendAsync(person, 100m);
        (await RefusedAsync(await AnswerAsync(person.Client, id, "Hello"))).Code.Should().Be("no_question");
        (await RefusedAsync(await UploadAsync(person.Client, $"{Url}/{id}/attachments?kind=Support"))).Code
            .Should().Be("not_draft");
        await DecidedAsync(manager, id, "RequestInformation", "Which trip was this?");

        await AttachAsync(person, id, "Support");
        (await RefusedAsync(await UploadAsync(person.Client, $"{Url}/{id}/attachments?kind=Invoice"))).Code
            .Should().Be("not_draft");
        (await AnswerAsync(person.Client, id, "  ")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AnswerAsync((await CreatePersonAsync()).Client, id, "Mine")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await AnswerAsync(person.Client, id, " To the site ")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await RefusedAsync(await AnswerAsync(person.Client, id, "Again"))).Code.Should().Be("no_question");

        var seen = await ViewAsync(manager, id);
        seen.GetProperty("status").GetString().Should().Be("Submitted");
        seen.GetProperty("decisions")[1].GetProperty("remarks").GetString().Should().Be("To the site");
        (await DecidedAsync(manager, id, "Approve")).GetProperty("status").GetString().Should().Be("Approved");
    }

    [Theory]
    [InlineData("Resubmit")]
    [InlineData("ProvideInformation")]
    public async Task ActionsOfTheEmployee_AreNotForApprovers(string action)
    {
        var person = await CreatePersonAsync();
        var id = await SendAsync(person, 100m);
        var step = (await RouteAsync(id)).Single();

        (await DecideAsync(await SignInAsync(person.ManagerUserId), id, step.Id, action, "x")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task LoginThatMadeTheRequest_NeverApprovesIt_EvenWhenLinkedToSomeoneElse()
    {
        var person = await CreatePersonAsync();
        var id = await SendAsync(person, 100m);
        var step = (await RouteAsync(id)).Single();
        var other = await CreatePersonAsync();
        await shared.AssignAsync(
            person.UserId, [PermissionKeys.ExpenseApprove], ScopeType.All, null, SharedApi.LongAgo);
        await BackupAsync(person.ManagerUserId, person.UserId);
        await using var db = database.CreateContext();
        await db.Users.Where(u => u.Id == other.UserId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.EmployeeId, (long?)null));
        await db.Users.Where(u => u.Id == person.UserId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.EmployeeId, other.EmployeeId));

        (await DecideAsync(person.Client, id, step.Id, "Approve")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>Approved by the manager, and sent back by the second level.</summary>
    private async Task<(Person Person, long Id, HttpClient Manager, HttpClient Finance)> SentBackByFinanceAsync()
    {
        var person = await CreatePersonAsync();
        var financeId = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        var (manager, finance) = (await SignInAsync(person.ManagerUserId), await SignInAsync(financeId));
        var id = await SendAsync(person, 500.01m);
        await DecidedAsync(manager, id, "Approve");
        await DecidedAsync(finance, id, "RequestCorrection", "Please check this");
        return (person, id, manager, finance);
    }

    private static Task<JsonElement> OwnAsync(Person person, long id) =>
        person.Client.GetFromJsonAsync<JsonElement>($"{Url}/{id}");

    /// <summary>Changes the request and sends it again.</summary>
    private static async Task<JsonElement> CorrectAsync(
        Person person, long id, Action<Dictionary<string, object?>> change)
    {
        var own = await OwnAsync(person, id);
        var input = Input(person, own);
        input["totalAmount"] = own.GetProperty("totalAmount").GetDecimal();
        change(input);
        var response = await SubmitAsync(person, id, await UpdateAsync(person, id, input));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<HttpResponseMessage> AnswerAsync(HttpClient client, long id, string text) =>
        client.PostAsJsonAsync($"{Url}/{id}/answer", new { text });

    private async Task<long> SecondVehicleAsync(Person person)
    {
        await using var db = database.CreateContext();
        var vehicle = new Vehicle
        {
            Brand = "Toyota", Model = "Corolla", Year = 2024, BranchId = person.BranchId,
            DepartmentId = person.DepartmentId,
            VehicleTypeId = await db.Set<VehicleType>().Where(t => t.NameEn == "Car").Select(t => t.Id).SingleAsync(),
        };
        vehicle.SetPlate(SharedApi.NewCode());
        db.Add(vehicle);
        await db.SaveChangesAsync();
        db.Add(new VehicleAssignment
        {
            VehicleId = vehicle.Id, EmployeeId = person.EmployeeId, IsPrimary = false,
            AssignmentTypeId = await db.Set<VehicleAssignmentType>().Select(t => t.Id).FirstAsync(),
            ValidFrom = Today.AddDays(-30),
        });
        await db.SaveChangesAsync();
        return vehicle.Id;
    }
}
