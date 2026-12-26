using Fems.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> setting)
    {
        setting.Property(s => s.Key).HasMaxLength(100);
        setting.HasIndex(s => s.Key).IsUnique();
        setting.Property(s => s.Value).HasMaxLength(500);
        setting.Property(s => s.ValueType).HasConversion<string>().HasMaxLength(20);
    }
}
