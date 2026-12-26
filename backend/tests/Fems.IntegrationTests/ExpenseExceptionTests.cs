using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.Domain.Audit;
using Fems.Domain.Expenses;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>A missing receipt (decision Q18) and a traffic fine (decisions Q3 and Q26), task 3.6.</summary>
public sealed partial class ExpenseRequestTests
{
    [Fact]
    public async Task MissingReceipt_NeedsAReason_AndTheFinanceManager_AlsoForASmallAmount()
    {
        var person = await CreatePersonAsync();
        var input = WithoutReceipt(person, null);
        var draft = await CreateAsync(person, input);
        var id = draft.GetProperty("id").GetInt64();
        (await RefusedAsync(await SubmitAsync(person, id, draft)))
            .Should().Be(("needed_to_submit", "invoiceExceptionReason"));
        input["invoiceExceptionReason"] = " The machine had no paper ";
        input["rowVersion"] = Version(draft);
        draft = await UpdateAsync(person, id, input);
        // Nobody may allow it here yet.
        (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("no_approver");

        var financeId = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);

        // VAT is known only from a receipt.
        var own = await OwnAsync(person, id);
        own.GetProperty("hasVat").GetBoolean().Should().BeFalse();
        own.GetProperty("vatAmount").GetDecimal().Should().Be(0);
        own.GetProperty("invoiceExceptionReason").GetString().Should().Be("The machine had no paper");
        var steps = await RouteAsync(id);
        steps.Select(s => (s.State, s.IsInvoiceException)).Should().Equal(
            (ApprovalStepState.Active, false), (ApprovalStepState.Waiting, true));
        steps[1].Approvers.Should().ContainSingle(a => a.UserId == financeId);
        steps[1].WorkflowStepId.Should().BeNull();

        var (manager, finance) = (await SignInAsync(person.ManagerUserId), await SignInAsync(financeId));
        var seen = await DecidedAsync(manager, id, "Approve");
        seen.GetProperty("status").GetString().Should().Be("PendingApproval");
        seen.GetProperty("isInvoiceException").GetBoolean().Should().BeTrue();
        seen.GetProperty("invoiceExceptionReason").GetString().Should().Be("The machine had no paper");
        (await DecidedAsync(finance, id, "Approve")).GetProperty("status").GetString().Should().Be("Approved");
        await using var db = database.CreateContext();
        (await db.Set<AuditLog>().AnyAsync(l => l.EntityType == nameof(ExpenseRequest) && l.EntityId == id
            && l.NewValues!.Contains("The machine had no paper"))).Should().BeTrue();
    }

    [Fact]
    public async Task MissingReceipt_OfALargerAmount_IsAllowedInTheStepOfTheFinanceManager()
    {
        var person = await CreatePersonAsync();
        var financeId = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        var id = await SendWithoutReceiptAsync(person, 500.01m);

        var steps = await RouteAsync(id);

        steps.Should().HaveCount(2);
        steps[1].IsInvoiceException.Should().BeTrue();
        steps[1].WorkflowStepId.Should().NotBeNull();
        steps[1].Approvers.Should().Contain(a => a.UserId == financeId);
    }

    [Fact]
    public async Task MissingReceipt_IsNotAllowedByABackupWithoutThePermission()
    {
        var person = await CreatePersonAsync();
        var financeId = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        var id = await SendWithoutReceiptAsync(person, 100m);
        await DecidedAsync(await SignInAsync(person.ManagerUserId), id, "Approve");
        var backupId = await StarterRoleAsync("Approver", ScopeType.Branch, person.BranchId);
        await BackupAsync(financeId, backupId);
        var backup = await SignInAsync(backupId);
        var stepId = (await RouteAsync(id))[1].Id;

        (await RefusedAsync(await DecideAsync(backup, id, stepId, "Approve"))).Code.Should().Be("permission_needed");

        await shared.AssignAsync(backupId, [PermissionKeys.ExpenseApproveExceptionInvoice], ScopeType.Branch,
            person.BranchId, SharedApi.LongAgo);
        (await DecidedAsync(backup, id, "Approve")).GetProperty("status").GetString().Should().Be("Approved");
    }

    [Fact]
    public async Task FinanceManager_NeverAllowsTheirOwnMissingReceipt()
    {
        var person = await CreatePersonAsync();
        await AssignStarterAsync(person.UserId, "Finance Manager", ScopeType.Branch, person.BranchId);
        var draft = await CreateAsync(person, WithoutReceipt(person, "Lost"));
        var id = draft.GetProperty("id").GetInt64();
        (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("no_approver");

        var other = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await RouteAsync(id))[1].Approvers.Select(a => a.UserId).Should().Equal(other);
    }

    [Fact]
    public async Task ReceiptThatIsFound_EndsTheException()
    {
        var person = await CreatePersonAsync();
        await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        var id = await SendWithoutReceiptAsync(person, 100m);
        var manager = await SignInAsync(person.ManagerUserId);
        await DecidedAsync(manager, id, "RequestCorrection", "Please ask the shop for a copy");

        var changed = await AttachAsync(person, id, "Invoice");
        changed.GetProperty("isInvoiceException").GetBoolean().Should().BeFalse();
        // Still switched on in the form: the receipt counts.
        var input = WithoutReceipt(person, "Lost", 100m);
        input["rowVersion"] = Version(changed);
        changed = await UpdateAsync(person, id, input);
        changed.GetProperty("isInvoiceException").GetBoolean().Should().BeFalse();
        (await SubmitAsync(person, id, changed)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await RouteAsync(id, 2)).Should().ContainSingle().Which.State.Should().Be(ApprovalStepState.Active);
        (await DecidedAsync(manager, id, "Approve")).GetProperty("status").GetString().Should().Be("Approved");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReceiptThatGetsLostInACorrection_OrAnotherReason_AsksTheFinanceManager(bool sentWithReceipt)
    {
        var person = await CreatePersonAsync();
        var financeId = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        await AssignStarterAsync(financeId, "General Manager", ScopeType.Branch, person.BranchId);
        var (manager, finance) = (await SignInAsync(person.ManagerUserId), await SignInAsync(financeId));
        var id = sentWithReceipt ? await SendAsync(person, 2000.01m) : await SendWithoutReceiptAsync(person, 2000.01m);
        await DecidedAsync(manager, id, "Approve");
        await DecidedAsync(finance, id, "Approve");
        await DecidedAsync(finance, id, "RequestCorrection", "The receipt is of another shop");
        if (sentWithReceipt)
        {
            var file = (await OwnAsync(person, id)).GetProperty("attachments")[0].GetProperty("id").GetInt64();
            (await person.Client.PostAsync($"{Url}/{id}/attachments/{file}/remove", null)).StatusCode
                .Should().Be(HttpStatusCode.OK);
        }

        await CorrectAsync(person, id, input =>
        {
            (input["isInvoiceException"], input["invoiceExceptionReason"]) = (true, "It is lost");
        });

        var steps = await RouteAsync(id, 2);
        steps.Take(2).Should().OnlyContain(s => s.State == ApprovalStepState.Approved && !s.IsInvoiceException);
        steps.Single(s => s.IsInvoiceException).State.Should().Be(ApprovalStepState.Active);
    }

    [Fact]
    public async Task Fine_WaitsUntilTheFinanceManagerDecidesWhoPays()
    {
        var (person, id, manager, finance, financeId) = await SentFineAsync();
        (await RouteAsync(id)).Select(s => s.IsFineDecision).Should().Equal(false, true);
        (await OwnAsync(person, id)).GetProperty("fineLiability").GetString().Should().Be("Undecided");
        var first = (await RouteAsync(id))[0].Id;
        (await RefusedAsync(await FineAsync(manager, id, first, "CompanyCost"))).Code.Should().Be("permission_needed");
        await DecidedAsync(manager, id, "Approve");
        var step = (await RouteAsync(id))[1].Id;

        (await RefusedAsync(await DecideAsync(finance, id, step, "Approve"))).Code.Should().Be("fine_undecided");
        (await RefusedAsync(await FineAsync(finance, id, step, null))).Should().Be(("fine_undecided", "fineLiability"));
        (await RefusedAsync(await FineAsync(finance, id, step, "Undecided"))).Code.Should().Be("fine_undecided");
        (await RefusedAsync(await FineAsync(finance, id, step, "CompanyCost", " "))).Code.Should().Be("reason_needed");
        (await FineAsync(finance, id, step, "Nobody")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await FineAsync(finance, id, step, "UnderInvestigation")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await RefusedAsync(await DecideAsync(finance, id, step, "Approve"))).Code.Should().Be("fine_undecided");
        (await FineAsync(finance, id, step, "EmployeeLiability")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await RefusedAsync(await DecideAsync(finance, id, step, "Approve"))).Code.Should().Be("fine_of_employee");
        (await FineAsync(finance, id, step, "CompanyCost")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await DecidedAsync(finance, id, "Approve")).GetProperty("status").GetString().Should().Be("Approved");

        var own = await OwnAsync(person, id);
        own.GetProperty("fineLiability").GetString().Should().Be("CompanyCost");
        await using var db = database.CreateContext();
        (await db.Set<ApprovalHistory>().Where(h => h.RequestId == id && h.Action == ApprovalAction.DecideFine)
            .OrderBy(h => h.Id).Select(h => new { h.FineLiability, h.ActorUserId }).ToListAsync())
            .Should().Equal(
                new { FineLiability = (FineLiability?)FineLiability.UnderInvestigation, ActorUserId = financeId },
                new { FineLiability = (FineLiability?)FineLiability.EmployeeLiability, ActorUserId = financeId },
                new { FineLiability = (FineLiability?)FineLiability.CompanyCost, ActorUserId = financeId });
    }

    [Fact]
    public async Task Fine_DecisionLeavesAQuestionOpen_AndANewAmountAsksAgain()
    {
        var (person, id, manager, finance, _) = await SentFineAsync();
        await DecidedAsync(manager, id, "Approve");
        var step = (await RouteAsync(id))[1].Id;
        await DecidedAsync(finance, id, "RequestInformation", "Who was driving?");
        await FineAsync(finance, id, step, "UnderInvestigation");
        (await AnswerAsync(person.Client, id, "Me")).StatusCode.Should().Be(HttpStatusCode.OK);
        await FineAsync(finance, id, step, "CompanyCost");
        await DecidedAsync(finance, id, "RequestCorrection", "Wrong amount");

        var fine = await FineCategoryAsync();
        await CorrectAsync(person, id, input => (input["totalAmount"], input["categoryId"]) = (150m, fine));

        (await OwnAsync(person, id)).GetProperty("fineLiability").GetString().Should().Be("Undecided");
        (await RouteAsync(id, 2)).Select(s => s.State).Should().Equal(
            ApprovalStepState.Active, ApprovalStepState.Waiting);
    }

    [Fact]
    public async Task Fine_IsNotDecidedOnAnOrdinaryRequest()
    {
        var person = await CreatePersonAsync();
        var financeId = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        var id = await SendAsync(person, 500.01m);
        await DecidedAsync(await SignInAsync(person.ManagerUserId), id, "Approve");

        (await RefusedAsync(await FineAsync(
            await SignInAsync(financeId), id, (await RouteAsync(id))[1].Id, "CompanyCost"))).Code
            .Should().Be("not_a_fine");
        (await OwnAsync(person, id)).GetProperty("fineLiability").ValueKind.Should().Be(JsonValueKind.Null);
    }

    private static Dictionary<string, object?> WithoutReceipt(Person person, string? reason, decimal amount = 100m)
    {
        var input = Input(person);
        (input["totalAmount"], input["isInvoiceException"], input["invoiceExceptionReason"]) = (amount, true, reason);
        return input;
    }

    private static async Task<long> SendWithoutReceiptAsync(Person person, decimal amount)
    {
        var draft = await CreateAsync(person, WithoutReceipt(person, "Lost", amount));
        var id = draft.GetProperty("id").GetInt64();
        (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
        return id;
    }

    private async Task<long> FineCategoryAsync()
    {
        await using var db = database.CreateContext();
        return await db.Set<ExpenseCategory>().Where(c => c.IsFine && c.IsActive && !c.RequiresSupplier
            && !db.Set<ExpenseCategory>().Any(child => child.ParentId == c.Id)).Select(c => c.Id).FirstAsync();
    }

    private async Task<(Person Person, long Id, HttpClient Manager, HttpClient Finance, long FinanceId)> SentFineAsync()
    {
        var person = await CreatePersonAsync();
        var financeId = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        var fine = person with { CategoryId = await FineCategoryAsync() };
        return (person, await SendAsync(fine, 100m), await SignInAsync(person.ManagerUserId),
            await SignInAsync(financeId), financeId);
    }

    private static Task<HttpResponseMessage> FineAsync(
        HttpClient client, long id, long stepId, string? fineLiability, string remarks = "Checked") =>
        client.PostAsJsonAsync(
            $"/api/approvals/{id}/decisions", new { stepId, action = "DecideFine", remarks, fineLiability });
}
