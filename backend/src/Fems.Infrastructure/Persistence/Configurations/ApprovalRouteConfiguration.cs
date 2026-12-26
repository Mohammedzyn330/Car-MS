using Fems.Domain.Approvals;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Fems.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class ApprovalRouteConfiguration
    : IEntityTypeConfiguration<ApprovalRouteSnapshot>, IEntityTypeConfiguration<ApprovalStep>,
        IEntityTypeConfiguration<ApprovalStepApprover>, IEntityTypeConfiguration<ApprovalHistory>
{
    public void Configure(EntityTypeBuilder<ApprovalRouteSnapshot> route)
    {
        route.ToTable("ApprovalRouteSnapshots");
        route.HasIndex(r => new { r.RequestId, r.RequestVersionNo }).IsUnique();
        route.HasOne<ExpenseRequest>().WithMany().HasForeignKey(r => r.RequestId).OnDelete(DeleteBehavior.Restrict);
        route.HasOne<ApprovalWorkflow>().WithMany().HasForeignKey(r => r.WorkflowId).OnDelete(DeleteBehavior.Restrict);
        route.HasOne<Branch>().WithMany().HasForeignKey(r => r.BranchId).OnDelete(DeleteBehavior.Restrict);
        route.HasOne<Department>().WithMany().HasForeignKey(r => r.DepartmentId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<ApprovalStep> step)
    {
        step.ToTable("ApprovalSteps");
        step.Property(s => s.State).HasConversion<string>().HasMaxLength(20);
        step.HasIndex(s => new { s.RouteId, s.StepOrder }).IsUnique();
        step.HasOne<ApprovalRouteSnapshot>().WithMany(r => r.Steps).HasForeignKey(s => s.RouteId)
            .OnDelete(DeleteBehavior.Restrict);
        step.HasOne<ApprovalWorkflowStep>().WithMany().HasForeignKey(s => s.WorkflowStepId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<ApprovalStepApprover> approver)
    {
        approver.ToTable("ApprovalStepApprovers");
        approver.HasIndex(a => new { a.StepId, a.UserId }).IsUnique();
        approver.HasOne<ApprovalStep>().WithMany(s => s.Approvers).HasForeignKey(a => a.StepId)
            .OnDelete(DeleteBehavior.Restrict);
        approver.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<ApprovalHistory> history)
    {
        // The trigger refuses changes and deletes. EF must know it is there to save new rows.
        history.ToTable("ApprovalHistory", table =>
        {
            table.HasTrigger("TR_ApprovalHistory_AppendOnly");
            table.HasCheckConstraint("CK_ApprovalHistory_Remarks", 
                "Action IN ('Approve', 'Resubmit') OR Remarks IS NOT NULL");
        });
        history.Property(h => h.Action).HasConversion<string>().HasMaxLength(30);
        history.Property(h => h.FromStatus).HasConversion<string>().HasMaxLength(30);
        history.Property(h => h.ToStatus).HasConversion<string>().HasMaxLength(30);
        history.Property(h => h.FineLiability).HasConversion<string>().HasMaxLength(30);
        history.Property(h => h.Remarks).HasMaxLength(1000);
        history.HasOne<ExpenseRequest>().WithMany().HasForeignKey(h => h.RequestId).OnDelete(DeleteBehavior.Restrict);
        history.HasOne<ApprovalStep>().WithMany().HasForeignKey(h => h.StepId).OnDelete(DeleteBehavior.Restrict);
        history.HasOne<User>().WithMany().HasForeignKey(h => h.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        history.HasOne<User>().WithMany().HasForeignKey(h => h.OnBehalfOfUserId).OnDelete(DeleteBehavior.Restrict);
    }
}
