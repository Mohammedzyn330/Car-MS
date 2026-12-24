using Fems.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Audit;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public const int NameLength = 500;

    public void Configure(EntityTypeBuilder<AuditLog> log)
    {
        // The migration makes the trigger, which refuses every change and delete.
        log.ToTable("AuditLogs", table => table.HasTrigger("TR_AuditLogs_AppendOnly"));
        log.Property(l => l.Action).HasConversion<string>().HasMaxLength(20);
        log.Property(l => l.EntityType).HasMaxLength(100);
        log.Property(l => l.EntityName).HasMaxLength(NameLength);
        log.Property(l => l.IpAddress).HasMaxLength(45);
        log.Property(l => l.CorrelationId).HasMaxLength(100);
        log.HasIndex(l => l.At);
        log.HasIndex(l => new { l.EntityType, l.EntityId });
        log.HasIndex(l => l.UserId);
    }
}
