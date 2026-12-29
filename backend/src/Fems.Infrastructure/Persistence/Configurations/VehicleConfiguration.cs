using Fems.Domain.Common;
using Fems.Domain.Files;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class VehicleConfiguration
    : IEntityTypeConfiguration<VehicleType>, IEntityTypeConfiguration<Company>, IEntityTypeConfiguration<VehicleAssignmentType>,
      IEntityTypeConfiguration<Vehicle>, IEntityTypeConfiguration<VehicleAssignment>,
      IEntityTypeConfiguration<VehicleDocument>
{
    public void Configure(EntityTypeBuilder<VehicleType> type) => ConfigureLookup(type, "VehicleTypes");

    public void Configure(EntityTypeBuilder<Company> company) => ConfigureLookup(company, "Companies");

    public void Configure(EntityTypeBuilder<VehicleAssignmentType> type) => ConfigureLookup(type, "VehicleAssignmentTypes");

    public void Configure(EntityTypeBuilder<Vehicle> vehicle)
    {
        vehicle.ToTable("Vehicles", table => table.HasCheckConstraint(
            "CK_Vehicles_Odometer",
            "(LatestOdometer IS NULL AND LatestOdometerDate IS NULL) OR (LatestOdometer >= 0 AND LatestOdometerDate IS NOT NULL)"));
        vehicle.Property(v => v.VehicleNo).HasMaxLength(30)
            .HasComputedColumnSql("'VEH-' + CASE WHEN [Id] < 1000000 THEN RIGHT('00000' + CONVERT(varchar(20), [Id]), 6) ELSE CONVERT(varchar(20), [Id]) END");
        vehicle.Property(v => v.PlateNumber).HasMaxLength(20);
        vehicle.Property(v => v.PlateKey).HasMaxLength(20);
        // Named after the form field, because the refusal takes the field from the index name.
        vehicle.HasIndex(v => v.PlateKey, "IX_Vehicles_PlateNumber").IsUnique().HasFilter("[Status] <> 'Disposed'");
        vehicle.Property(v => v.Brand).HasMaxLength(50);
        vehicle.Property(v => v.Model).HasMaxLength(50);
        vehicle.Property(v => v.Color).HasMaxLength(30);
        vehicle.Property(v => v.Vin).HasMaxLength(17);
        vehicle.HasIndex(v => v.Vin).IsUnique().HasFilter("[Vin] IS NOT NULL");
        vehicle.Property(v => v.SequenceNumber).HasMaxLength(20);
        vehicle.HasIndex(v => v.SequenceNumber).IsUnique().HasFilter("[SequenceNumber] IS NOT NULL");
        vehicle.Property(v => v.TammDriverId).HasMaxLength(20);
        vehicle.Property(v => v.Ownership).HasConversion<string>().HasMaxLength(20);
        vehicle.Property(v => v.Status).HasConversion<string>().HasMaxLength(20);
        vehicle.HasOne<StoredFile>().WithMany().HasForeignKey(v => v.PhotoFileId).OnDelete(DeleteBehavior.Restrict);
        vehicle.HasOne(v => v.VehicleType).WithMany().HasForeignKey(v => v.VehicleTypeId).OnDelete(DeleteBehavior.Restrict);
        vehicle.HasOne(v => v.Company).WithMany().HasForeignKey(v => v.CompanyId).OnDelete(DeleteBehavior.Restrict);
        vehicle.HasOne(v => v.Branch).WithMany().HasForeignKey(v => v.BranchId).OnDelete(DeleteBehavior.Restrict);
        vehicle.HasOne(v => v.Department).WithMany().HasForeignKey(v => v.DepartmentId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<VehicleAssignment> assignment)
    {
        assignment.ToTable("VehicleAssignments", table =>
            table.HasCheckConstraint("CK_VehicleAssignments_Dates", "ValidTo IS NULL OR ValidTo >= ValidFrom"));
        assignment.Property(a => a.Remarks).HasMaxLength(500);
        assignment.HasIndex(a => new { a.VehicleId, a.EmployeeId, a.ValidFrom, a.ValidTo });
        assignment.HasOne<Vehicle>().WithMany().HasForeignKey(a => a.VehicleId).OnDelete(DeleteBehavior.Restrict);
        assignment.HasOne(a => a.Employee).WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        assignment.HasOne(a => a.AssignmentType).WithMany().HasForeignKey(a => a.AssignmentTypeId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<VehicleDocument> document)
    {
        document.ToTable("VehicleDocuments", table =>
            table.HasCheckConstraint("CK_VehicleDocuments_Dates", "IssueDate IS NULL OR ExpiryDate >= IssueDate"));
        document.Property(d => d.Type).HasConversion<string>().HasMaxLength(20);
        document.Property(d => d.Name).HasMaxLength(100);
        document.Property(d => d.Provider).HasMaxLength(150);
        document.Property(d => d.Reference).HasMaxLength(100);
        // One current document of each kind. SQL Server treats two empty names as equal here.
        document.HasIndex(d => new { d.VehicleId, d.Type, d.Name }, "IX_VehicleDocuments_Type")
            .IsUnique().HasFilter("[IsCurrent] = 1");
        document.HasIndex(d => d.ExpiryDate);
        document.HasOne<Vehicle>().WithMany().HasForeignKey(d => d.VehicleId).OnDelete(DeleteBehavior.Restrict);
        document.HasOne(d => d.File).WithMany().HasForeignKey(d => d.FileId).OnDelete(DeleteBehavior.Restrict);
        document.HasOne(d => d.ResponsibleEmployee).WithMany()
            .HasForeignKey(d => d.ResponsibleEmployeeId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureLookup<T>(EntityTypeBuilder<T> lookup, string table) where T : Lookup
    {
        lookup.ToTable(table);
        lookup.Property(l => l.NameEn).HasMaxLength(100);
        lookup.HasIndex(l => l.NameEn).IsUnique();
        lookup.Property(l => l.NameAr).HasMaxLength(100);
        lookup.HasIndex(l => l.NameAr).IsUnique();
    }
}
