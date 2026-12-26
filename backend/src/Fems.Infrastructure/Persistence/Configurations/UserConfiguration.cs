using Fems.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> user)
    {
        user.Property(u => u.Email).HasMaxLength(256);
        user.Property(u => u.NormalizedEmail).HasMaxLength(256);
        user.HasIndex(u => u.NormalizedEmail).IsUnique();
        user.Property(u => u.PasswordHash).HasMaxLength(256);
        user.Property(u => u.PendingPasswordHash).HasMaxLength(256);
        user.HasOne<User>().WithMany().HasForeignKey(u => u.PendingPasswordBy).OnDelete(DeleteBehavior.Restrict);
        user.Property(u => u.SecurityStamp).HasMaxLength(64);
        user.Property(u => u.PreferredLanguage).HasMaxLength(2);
        user.HasOne(u => u.Employee).WithOne().HasForeignKey<User>(u => u.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}
