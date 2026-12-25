using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Persistence;

/// <summary>
/// The example thresholds of BRD 7.1 as a starting point the admin can change (decision Q1). They are added once,
/// to a database without any workflow.
/// </summary>
internal static class WorkflowSeeder
{
    public static void Seed(DbContext db)
    {
        if (db.Set<ApprovalWorkflow>().Any()) return;

        var names = new[] { "Finance Manager", "General Manager", "Authorized Executive" };
        var roles = db.Set<Role>().Where(r => names.Contains(r.Name)).ToDictionary(r => r.Name, r => r.Id);
        if (roles.Count != names.Length) return; // Renamed by the admin: then the admin builds the workflow.

        ApprovalWorkflowStep Step(int order, string role, decimal above) => new()
        {
            StepOrder = order, ApproverType = ApproverType.Role, RoleId = roles[role], MinAmount = above,
        };

        db.Add(new ApprovalWorkflow
        {
            Name = "Standard approval",
            ValidFrom = DateOnly.FromDateTime(DateTime.UtcNow),
            Rules = [new ApprovalWorkflowRule { Priority = 100 }],
            Steps =
            [
                new ApprovalWorkflowStep { StepOrder = 1, ApproverType = ApproverType.DepartmentManager },
                Step(2, names[0], 500), Step(3, names[1], 2000), Step(4, names[2], 5000),
            ],
        });
        db.SaveChanges();
    }
}
