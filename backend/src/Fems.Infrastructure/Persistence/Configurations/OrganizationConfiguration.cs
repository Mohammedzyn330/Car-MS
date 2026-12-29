using Fems.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fems.Infrastructure.Persistence.Configurations;

internal sealed class OrganizationConfiguration
    : IEntityTypeConfiguration<Branch>, IEntityTypeConfiguration<Department>, IEntityTypeConfiguration<Employee>,
      IEntityTypeConfiguration<Vendor>, IEntityTypeConfiguration<VendorBankDetails>
{
    private const int CodeLength = 20;
    private const int NameLength = 150;
    private const int PhoneLength = 20;
    private const int EmailLength = 256;

    public void Configure(EntityTypeBuilder<Branch> branch)
    {
        branch.ToTable("Branches");
        branch.Property(b => b.Code).HasMaxLength(CodeLength);
        branch.HasIndex(b => b.Code).IsUnique();
        branch.Property(b => b.Name).HasMaxLength(NameLength);
        branch.Property(b => b.Address).HasMaxLength(300);
        branch.Property(b => b.Phone).HasMaxLength(PhoneLength);
        branch.Property(b => b.Email).HasMaxLength(EmailLength);
        branch.HasOne(b => b.Manager).WithMany().HasForeignKey(b => b.ManagerEmployeeId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<Department> department)
    {
        department.ToTable("Departments");
        department.Property(d => d.Code).HasMaxLength(CodeLength);
        department.HasIndex(d => d.Code).IsUnique();
        department.Property(d => d.Name).HasMaxLength(NameLength);
        department.HasOne(d => d.Branch).WithMany().HasForeignKey(d => d.BranchId).OnDelete(DeleteBehavior.Restrict);
        department.HasOne(d => d.Manager).WithMany().HasForeignKey(d => d.ManagerEmployeeId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<Employee> employee)
    {
        employee.ToTable("Employees");
        employee.Property(e => e.EmployeeNo).HasMaxLength(CodeLength);
        employee.HasIndex(e => e.EmployeeNo).IsUnique();
        employee.Property(e => e.Name).HasMaxLength(NameLength);
        employee.Property(e => e.NameAr).HasMaxLength(NameLength);
        employee.Property(e => e.NationalId).HasMaxLength(10);
        employee.HasIndex(e => e.NationalId).IsUnique().HasFilter("[NationalId] IS NOT NULL");
        employee.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        employee.Property(e => e.JobTitle).HasMaxLength(100);
        employee.Property(e => e.Mobile).HasMaxLength(PhoneLength);
        employee.Property(e => e.Email).HasMaxLength(EmailLength);
        employee.Property(e => e.EmploymentStatus).HasConversion<string>().HasMaxLength(20);
        employee.HasOne(e => e.Branch).WithMany().HasForeignKey(e => e.BranchId).OnDelete(DeleteBehavior.Restrict);
        employee.HasOne(e => e.Department).WithMany().HasForeignKey(e => e.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        employee.HasOne(e => e.ReportingManager).WithMany().HasForeignKey(e => e.ReportingManagerId).OnDelete(DeleteBehavior.Restrict);
    }

    public void Configure(EntityTypeBuilder<Vendor> vendor)
    {
        vendor.ToTable("Vendors");
        vendor.Property(v => v.Code).HasMaxLength(CodeLength);
        vendor.HasIndex(v => v.Code).IsUnique();
        vendor.Property(v => v.Name).HasMaxLength(NameLength);
        vendor.Property(v => v.Type).HasConversion<string>().HasMaxLength(20);
        vendor.Property(v => v.VatNumber).HasMaxLength(15);
        vendor.Property(v => v.ContactName).HasMaxLength(NameLength);
        vendor.Property(v => v.Phone).HasMaxLength(PhoneLength);
        vendor.Property(v => v.Email).HasMaxLength(EmailLength);
    }

    public void Configure(EntityTypeBuilder<VendorBankDetails> details)
    {
        details.ToTable("VendorBankDetails");
        details.HasIndex(d => d.VendorId).IsUnique();
        details.HasOne<Vendor>().WithMany().HasForeignKey(d => d.VendorId).OnDelete(DeleteBehavior.Restrict);
        details.Property(d => d.BankName).HasMaxLength(NameLength);
        details.Property(d => d.AccountName).HasMaxLength(NameLength);
        details.Property(d => d.Iban).HasMaxLength(34);
    }
}
