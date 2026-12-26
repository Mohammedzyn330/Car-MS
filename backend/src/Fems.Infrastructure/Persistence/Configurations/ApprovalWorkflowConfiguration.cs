using Fems.Domain.Access;
using Fems.Domain.Approvals;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Fems.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class ApprovalWorkflowConfiguration
    : IEntityTypeConfiguration<ApprovalWorkflow>, IEntityTypeConfiguration<ApprovalWorkflowRule>,
        IEntityTypeConfiguration<ApprovalWorkflowStep>
{
    public void Configure(EntityTypeBuilder<ApprovalWorkflow> workflow)
    {
        workflow.ToTable("ApprovalWorkflows");
        workflow.Property(w => w.Name).HasMaxLength(100);
        workflow.HasIndex(w => w.Name).IsUnique().HasFilter("[IsCurrent] = 1");
        workflow.HasIndex(w => w.PreviousId).IsUnique(); // A version is replaced once.
        workflow.HasOne<ApprovalWorkflow>().WithMany().HasForeignKey(w => w.PreviousId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<ApprovalWorkflowRule> rule)
    {
        rule.ToTable("ApprovalWorkflowRules");
        rule.Property(r => r.MinAmount).HasPrecision(18, 2);
        rule.Property(r => r.MaxAmount).HasPrecision(18, 2);
        rule.Property(r => r.RequestType).HasConversion<string>().HasMaxLength(20);
        rule.HasOne<ApprovalWorkflow>().WithMany(w => w.Rules).HasForeignKey(r => r.WorkflowId)
            .OnDelete(DeleteBehavior.Restrict);
        rule.HasOne<Branch>().WithMany().HasForeignKey(r => r.BranchId).OnDelete(DeleteBehavior.Restrict);
        rule.HasOne<Department>().WithMany().HasForeignKey(r => r.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        rule.HasOne<ExpenseCategory>().WithMany().HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<ApprovalWorkflowStep> step)
    {
        step.ToTable("ApprovalWorkflowSteps");
        step.Property(s => s.ApproverType).HasConversion<string>().HasMaxLength(30);
        step.Property(s => s.ScopeRule).HasConversion<string>().HasMaxLength(20);
        step.Property(s => s.MinAmount).HasPrecision(18, 2);
        step.HasIndex(s => new { s.WorkflowId, s.StepOrder }).IsUnique();
        step.HasOne<ApprovalWorkflow>().WithMany(w => w.Steps).HasForeignKey(s => s.WorkflowId)
            .OnDelete(DeleteBehavior.Restrict);
        step.HasOne<Role>().WithMany().HasForeignKey(s => s.RoleId).OnDelete(DeleteBehavior.Restrict);
        step.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
