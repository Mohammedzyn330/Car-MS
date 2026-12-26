using System.Net;
using System.Net.Http.Json;
using Fems.Application.Access;
using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace Fems.IntegrationTests;

/// <summary>The approval route of a request that is sent (task 3.2). "Standard approval" of BRD 7.1 applies.</summary>
public sealed partial class ExpenseRequestTests
{
    [Fact]
    public async Task Sent_KeepsTheRouteOfThatMoment()
    {
        var person = await CreatePersonAsync();
        var finance = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        var otherBranch = await StarterRoleAsync("Finance Manager", ScopeType.Branch, (await CreatePersonAsync()).BranchId);
        var ended = await StarterRoleAsync(
            "Finance Manager", ScopeType.Branch, person.BranchId, to: Today.AddDays(-2));

        var id = await SendAsync(person, 500.01m);

        var steps = await RouteAsync(id);
        steps.Select(s => s.State).Should().Equal(ApprovalStepState.Active, ApprovalStepState.Waiting);
        steps[0].Approvers.Select(a => a.UserId).Should().Equal(person.ManagerUserId);
        steps[1].Approvers.Select(a => a.UserId).Should().Contain(finance)
            .And.NotContain(new[] { otherBranch, ended, person.ManagerUserId, person.UserId });

        // Neither another manager nor a role that ends changes a request that is on its way (BRD 7.2).
        await using (var db = database.CreateContext())
        {
            await db.Set<Department>().Where(d => d.Id == person.DepartmentId)
                .ExecuteUpdateAsync(u => u.SetProperty(d => d.ManagerEmployeeId, (long?)null));
            await db.UserRoleAssignments.Where(a => a.UserId == finance)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.EndedAt, DateTime.UtcNow));
        }

        (await RouteAsync(id)).Should().BeEquivalentTo(steps);
        var (nextId, next) = await CompleteDraftAsync(person);
        (await RefusedAsync(await SubmitAsync(person, nextId, next))).Code.Should().Be("no_approver");
    }

    [Fact]
    public async Task SmallAmount_AsksOnlyTheDepartmentManager()
    {
        var person = await CreatePersonAsync();

        var steps = await RouteAsync(await SendAsync(person, 500m));

        steps.Should().ContainSingle().Which.Approvers.Should().ContainSingle()
            .Which.UserId.Should().Be(person.ManagerUserId);
    }

    [Fact]
    public async Task ManagerWhoMayNotApproveHere_StopsTheSending_AndKeepsTheDraft()
    {
        var person = await CreatePersonAsync();
        await using var db = database.CreateContext();
        var (id, draft) = await CompleteDraftAsync(person);
        await db.UserRoleAssignments.Where(a => a.UserId == person.ManagerUserId)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.EndedAt, DateTime.UtcNow));
        await shared.AssignAsync(
            person.ManagerUserId, [PermissionKeys.FinanceVerify], ScopeType.All, null, SharedApi.LongAgo);
        (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("no_approver");

        // The scope Own is about their own requests, not about those of the department.
        await shared.AssignAsync(
            person.ManagerUserId, [PermissionKeys.ExpenseApprove], ScopeType.Own, null, SharedApi.LongAgo);
        (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("no_approver");
        var kept = await db.Set<ExpenseRequest>().AsNoTracking().SingleAsync(r => r.Id == id);
        (kept.RequestStatus, kept.RequestNo, kept.CurrentVersion).Should().Be((RequestStatus.Draft, null, 0));
        (await db.Set<ApprovalRouteSnapshot>().AnyAsync(r => r.RequestId == id)).Should().BeFalse();

        await shared.AssignAsync(
            person.ManagerUserId, [PermissionKeys.ExpenseApprove], ScopeType.Department, person.DepartmentId, SharedApi.LongAgo);
        (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OwnRequestOfTheDepartmentManager_GoesToTheFinanceManager()
    {
        var person = await CreatePersonAsync();
        var finance = await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        await MakeManagerAsync(person);
        await shared.AssignAsync(
            person.UserId, [PermissionKeys.ExpenseApprove], ScopeType.All, null, SharedApi.LongAgo);

        var steps = await RouteAsync(await SendAsync(person, 100m));

        steps.Select(s => s.State).Should().Equal(ApprovalStepState.Skipped, ApprovalStepState.Active);
        steps[0].Approvers.Should().BeEmpty();
        steps[1].Approvers.Select(a => a.UserId).Should().Contain(finance).And.NotContain(person.UserId);
    }

    [Fact]
    public async Task OwnRequestOfTheTopApprover_NeedsABackupWhoMayApprove()
    {
        var person = await CreatePersonAsync();
        await StarterRoleAsync("Finance Manager", ScopeType.Branch, person.BranchId);
        await StarterRoleAsync("General Manager", ScopeType.Branch, person.BranchId);
        await using var db = database.CreateContext();
        await AssignStarterAsync(person.UserId, "Authorized Executive", ScopeType.All, null);
        var (id, draft) = await CompleteDraftAsync(person, 5000.01m);
        (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("no_approver");

        var backup = await UserAsync();
        db.Add(new ApproverBackup { UserId = person.UserId, BackupUserId = backup, ValidFrom = Today });
        await db.SaveChangesAsync();
        (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("no_approver");

        await shared.AssignAsync(
            backup, [PermissionKeys.ExpenseApprove], ScopeType.Branch, person.BranchId, SharedApi.LongAgo);
        (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
        var steps = await RouteAsync(id);
        steps.Should().HaveCount(5);
        steps[3].State.Should().Be(ApprovalStepState.Skipped);
        steps[4].ByBackup.Should().BeTrue();
        steps[4].Approvers.Select(a => a.UserId).Should().Equal(backup);
        steps.SelectMany(s => s.Approvers).Should().NotContain(a => a.UserId == person.UserId);
    }

    [Fact]
    public async Task ChangedRoute_CountsForNewRequestsOnly_AndNoRouteStopsTheSending()
    {
        var person = await CreatePersonAsync();
        var sent = await SendAsync(person, 100m);
        await using var db = database.CreateContext();
        var active = await db.Set<ApprovalWorkflow>().Where(w => w.IsActive).Select(w => w.Id).ToListAsync();
        await db.Set<ApprovalWorkflow>().ExecuteUpdateAsync(u => u.SetProperty(w => w.IsActive, false));
        try
        {
            var (id, draft) = await CompleteDraftAsync(person);
            (await RefusedAsync(await SubmitAsync(person, id, draft))).Code.Should().Be("no_route");

            var special = new ApprovalWorkflow
            {
                Name = $"Route {Guid.NewGuid():N}", ValidFrom = Today,
                Rules = [new ApprovalWorkflowRule { Priority = 1, BranchId = person.BranchId }],
                Steps = [new ApprovalWorkflowStep
                {
                    StepOrder = 1, ApproverType = ApproverType.SpecificUser, UserId = person.ManagerUserId,
                }],
            };
            db.Add(special);
            await db.SaveChangesAsync();
            (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
            (await RouteWorkflowAsync(id)).Should().Be(special.Id);
            (await RouteWorkflowAsync(sent)).Should().NotBe(special.Id);
        }
        finally
        {
            await db.Set<ApprovalWorkflow>()
                .ExecuteUpdateAsync(u => u.SetProperty(w => w.IsActive, w => active.Contains(w.Id)));
        }
    }

    private async Task<long> SendAsync(Person person, decimal amount)
    {
        var (id, draft) = await CompleteDraftAsync(person, amount);
        (await SubmitAsync(person, id, draft)).StatusCode.Should().Be(HttpStatusCode.OK);
        return id;
    }

    private async Task<List<ApprovalStep>> RouteAsync(long requestId, int version = 1)
    {
        await using var db = database.CreateContext();
        var route = await db.Set<ApprovalRouteSnapshot>().AsNoTracking().Include(r => r.Steps)
            .ThenInclude(s => s.Approvers).SingleAsync(r => r.RequestId == requestId && r.RequestVersionNo == version);
        return [.. route.Steps.OrderBy(s => s.StepOrder)];
    }

    private async Task<long> RouteWorkflowAsync(long requestId)
    {
        await using var db = database.CreateContext();
        return await db.Set<ApprovalRouteSnapshot>().Where(r => r.RequestId == requestId).Select(r => r.WorkflowId)
            .SingleAsync();
    }

    private async Task MakeManagerAsync(Person person)
    {
        await using var db = database.CreateContext();
        await db.Set<Department>().Where(d => d.Id == person.DepartmentId)
            .ExecuteUpdateAsync(u => u.SetProperty(d => d.ManagerEmployeeId, person.EmployeeId));
    }

    private async Task<long> StarterRoleAsync(string role, ScopeType scope, long? placeId, DateOnly? to = null)
    {
        var userId = await UserAsync();
        await AssignStarterAsync(userId, role, scope, placeId, to);
        return userId;
    }

    private async Task AssignStarterAsync(
        long userId, string role, ScopeType scope, long? placeId, DateOnly? to = null)
    {
        await using var db = database.CreateContext();
        db.Add(new UserRoleAssignment
        {
            UserId = userId, RoleId = await db.Roles.Where(r => r.Name == role).Select(r => r.Id).SingleAsync(),
            ScopeType = scope, BranchId = placeId, ValidFrom = SharedApi.LongAgo, ValidTo = to,
        });
        await db.SaveChangesAsync();
    }

    private async Task<long> UserAsync()
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        (await shared.CreateUserAsync(email)).Succeeded.Should().BeTrue();
        await using var db = database.CreateContext();
        return await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
    }
}
