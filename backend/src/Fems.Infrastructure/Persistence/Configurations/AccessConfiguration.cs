using Fems.Domain.Access;
using Fems.Domain.Organization;
using Fems.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class AccessConfiguration
    : IEntityTypeConfiguration<Permission>, IEntityTypeConfiguration<Role>,
      IEntityTypeConfiguration<RolePermission>, IEntityTypeConfiguration<UserRoleAssignment>,
      IEntityTypeConfiguration<ApproverBackup>
{
    private const int KeyLength = 100;

    public void Configure(EntityTypeBuilder<Permission> permission)
    {
        permission.HasAlternateKey(p => p.Key);
        permission.Property(p => p.Key).HasMaxLength(KeyLength);
        permission.Property(p => p.Module).HasMaxLength(50);
        permission.Property(p => p.Description).HasMaxLength(300);
    }

    public void Configure(EntityTypeBuilder<Role> role)
    {
        role.Property(r => r.Name).HasMaxLength(100);
        role.HasIndex(r => r.Name).IsUnique();
        role.Property(r => r.Description).HasMaxLength(300);
        role.HasMany(r => r.Permissions).WithOne().HasForeignKey(p => p.RoleId).OnDelete(DeleteBehavior.Cascade);
    }

    public void Configure(EntityTypeBuilder<RolePermission> rolePermission)
    {
        rolePermission.ToTable("RolePermissions");
        rolePermission.Property(p => p.PermissionKey).HasMaxLength(KeyLength);
        rolePermission.HasIndex(p => new { p.RoleId, p.PermissionKey }).IsUnique();
        rolePermission.HasOne<Permission>().WithMany()
            .HasForeignKey(p => p.PermissionKey).HasPrincipalKey(p => p.Key).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<UserRoleAssignment> assignment)
    {
        assignment.Property(a => a.ScopeType).HasConversion<string>().HasMaxLength(20);
        assignment.Property(a => a.Confirmation).HasConversion<string>().HasMaxLength(20);
        assignment.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        assignment.HasOne<Role>().WithMany().HasForeignKey(a => a.RoleId).OnDelete(DeleteBehavior.Restrict);
        assignment.HasOne<Branch>().WithMany().HasForeignKey(a => a.BranchId).OnDelete(DeleteBehavior.Restrict);
        assignment.HasOne<Department>().WithMany().HasForeignKey(a => a.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        assignment.ToTable(table =>
        {
            table.HasCheckConstraint("CK_UserRoleAssignments_Scope", """
                (ScopeType IN ('All', 'Own') AND BranchId IS NULL AND DepartmentId IS NULL)
                OR (ScopeType = 'Branch' AND BranchId IS NOT NULL AND DepartmentId IS NULL)
                OR (ScopeType = 'Department' AND DepartmentId IS NOT NULL AND BranchId IS NULL)
                """);
            table.HasCheckConstraint("CK_UserRoleAssignments_Dates", "ValidTo IS NULL OR ValidTo >= ValidFrom");
        });
    }

    public void Configure(EntityTypeBuilder<ApproverBackup> backup)
    {
        backup.HasOne<User>().WithMany().HasForeignKey(b => b.UserId).OnDelete(DeleteBehavior.Restrict);
        backup.HasOne<User>().WithMany().HasForeignKey(b => b.BackupUserId).OnDelete(DeleteBehavior.Restrict);
        backup.ToTable("ApproverBackups", table =>
        {
            table.HasCheckConstraint("CK_ApproverBackups_OtherUser", "BackupUserId <> UserId");
            table.HasCheckConstraint("CK_ApproverBackups_Dates", "ValidTo IS NULL OR ValidTo >= ValidFrom");
        });
    }
}
