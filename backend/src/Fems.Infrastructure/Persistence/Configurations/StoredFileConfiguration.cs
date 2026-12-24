using Fems.Domain.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> file)
    {
        file.ToTable("StoredFiles");
        file.Property(f => f.OriginalName).HasMaxLength(200);
        file.Property(f => f.ContentType).HasMaxLength(100);
        file.Property(f => f.Sha256).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        file.Property(f => f.StoragePath).HasMaxLength(100);
        file.HasIndex(f => f.StoragePath).IsUnique();
        file.HasIndex(f => f.Sha256);
        file.Property(f => f.ScanStatus).HasConversion<string>().HasMaxLength(20);
    }
}
