using Fems.Domain.Approvals;
using Fems.Domain.Expenses;
using Fems.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class ApprovalRouteConfiguration
    : IEntityTypeConfiguration<ApprovalRouteSnapshot>, IEntityTypeConfiguration<ApprovalStep>,
        IEntityTypeConfiguration<ApprovalStepApprover>
{
    public void Configure(EntityTypeBuilder<ApprovalRouteSnapshot> route)
    {
        route.ToTable("ApprovalRouteSnapshots");
        route.HasIndex(r => new { r.RequestId, r.RequestVersionNo }).IsUnique();
        route.HasOne<ExpenseRequest>().WithMany().HasForeignKey(r => r.RequestId).OnDelete(DeleteBehavior.Restrict);
        route.HasOne<ApprovalWorkflow>().WithMany().HasForeignKey(r => r.WorkflowId).OnDelete(DeleteBehavior.Restrict);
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
}
