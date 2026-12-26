using Fems.Domain.Expenses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> category)
    {
        category.ToTable("ExpenseCategories", table =>
            table.HasCheckConstraint("CK_ExpenseCategories_Parent", "ParentId IS NULL OR ParentId <> Id"));
        category.Property(c => c.NameEn).HasMaxLength(100);
        category.Property(c => c.NameAr).HasMaxLength(100);
        category.Property(c => c.Description).HasMaxLength(300);
        // Two groups may both have an item "Other". SQL Server treats two empty parents as equal, so groups are unique too,
        // but only without the filter that EF adds by itself.
        category.HasIndex(c => new { c.ParentId, c.NameEn }, "IX_ExpenseCategories_NameEn").IsUnique().HasFilter(null);
        category.HasIndex(c => new { c.ParentId, c.NameAr }, "IX_ExpenseCategories_NameAr").IsUnique().HasFilter(null);
        category.HasOne(c => c.Parent).WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Restrict);
    }
}
