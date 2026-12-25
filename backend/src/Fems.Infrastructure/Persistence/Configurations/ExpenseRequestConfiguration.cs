using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class ExpenseRequestConfiguration
    : IEntityTypeConfiguration<ExpenseRequest>, IEntityTypeConfiguration<ExpenseAttachment>
{
    public void Configure(EntityTypeBuilder<ExpenseRequest> request)
    {
        request.ToTable("ExpenseRequests", table =>
        {
            table.HasCheckConstraint("CK_ExpenseRequests_TotalAmount", "TotalAmount IS NULL OR TotalAmount > 0");
            table.HasCheckConstraint("CK_ExpenseRequests_Vat", "TaxableAmount + VatAmount = TotalAmount");
        });
        request.Property(r => r.RequestType).HasConversion<string>().HasMaxLength(20);
        request.Property(r => r.RequestStatus).HasConversion<string>().HasMaxLength(30);
        request.Property(r => r.TotalAmount).HasPrecision(18, 2);
        request.Property(r => r.VatRate).HasPrecision(5, 2);
        request.Property(r => r.TaxableAmount).HasPrecision(18, 2);
        request.Property(r => r.VatAmount).HasPrecision(18, 2);
        request.Property(r => r.SupplierName).HasMaxLength(150);
        request.Property(r => r.Remarks).HasMaxLength(1000);
        request.HasIndex(r => r.RequesterEmployeeId);
        request.HasIndex(r => new { r.VehicleId, r.ExpenseDate });
        request.HasOne(r => r.RequesterEmployee).WithMany().HasForeignKey(r => r.RequesterEmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
        request.HasOne<Employee>().WithMany().HasForeignKey(r => r.ActualUserEmployeeId).OnDelete(DeleteBehavior.Restrict);
        request.HasOne(r => r.Vehicle).WithMany().HasForeignKey(r => r.VehicleId).OnDelete(DeleteBehavior.Restrict);
        request.HasOne(r => r.Category).WithMany().HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.Restrict);
        request.HasOne(r => r.Supplier).WithMany().HasForeignKey(r => r.SupplierId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<ExpenseAttachment> attachment)
    {
        attachment.ToTable("ExpenseAttachments");
        attachment.Property(a => a.Kind).HasConversion<string>().HasMaxLength(20);
        attachment.HasOne(a => a.Request).WithMany().HasForeignKey(a => a.RequestId).OnDelete(DeleteBehavior.Restrict);
        attachment.HasOne(a => a.File).WithMany().HasForeignKey(a => a.FileId).OnDelete(DeleteBehavior.Restrict);
    }
}
