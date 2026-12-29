using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Application.Vehicles;
using Fems.Domain.Common;
using Fems.Domain.Expenses;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Organization;

public sealed class PickListService(FemsDbContext db) : IPickListService
{
    private const int MaxItems = 50; // More than that, and the user types to search.

    public Task<IReadOnlyList<Reference>> BranchesAsync(string? search, CancellationToken cancellationToken) =>
        TakeAsync(
            db.Set<Branch>().Where(b => b.IsActive && (search == null || b.Name.Contains(search) || b.Code.Contains(search)))
                .OrderBy(b => b.Name).Select(b => new Reference(b.Id, b.Name)),
            cancellationToken);

    public Task<IReadOnlyList<Reference>> DepartmentsAsync(
        string? search, long? branchId, CancellationToken cancellationToken) =>
        TakeAsync(
            db.Set<Department>()
                .Where(d => d.IsActive && (search == null || d.Name.Contains(search) || d.Code.Contains(search)))
                .Where(d => branchId == null || d.BranchId == null || d.BranchId == branchId)
                .OrderBy(d => d.Name).Select(d => new Reference(d.Id, d.Name)),
            cancellationToken);

    public Task<IReadOnlyList<EmployeeReference>> EmployeesAsync(string? search, CancellationToken cancellationToken) =>
        TakeAsync(
            db.Set<Employee>()
                .Where(e => e.EmploymentStatus != EmploymentStatus.Left
                    && (search == null || e.Name.Contains(search) || e.NameAr!.Contains(search) || e.EmployeeNo.Contains(search)))
                .OrderBy(e => e.Name).Select(e => new EmployeeReference(e.Id, e.Name + " (" + e.EmployeeNo + ")", e.BranchId)),
            cancellationToken);

    public Task<IReadOnlyList<Reference>> RolesAsync(string? search, CancellationToken cancellationToken) =>
        TakeAsync(
            db.Roles.Where(r => r.IsActive && (search == null || r.Name.Contains(search)))
                .OrderBy(r => r.Name).Select(r => new Reference(r.Id, r.Name)),
            cancellationToken);

    public Task<IReadOnlyList<Reference>> UsersAsync(string? search, CancellationToken cancellationToken) =>
        TakeAsync(
            db.Users
                .Where(u => u.IsActive && (search == null || u.Email.Contains(search)
                    || (u.Employee != null && u.Employee.Name.Contains(search))))
                .OrderBy(u => u.Email)
                .Select(u => new Reference(u.Id, u.Employee == null ? u.Email : u.Employee.Name + " (" + u.Email + ")")),
            cancellationToken);

    public Task<IReadOnlyList<LookupReference>> VehicleTypesAsync(string? search, CancellationToken cancellationToken) =>
        TakeAsync(
            Lookups<VehicleType>(search).Select(l => new LookupReference(l.Id, l.NameEn, l.NameAr)), cancellationToken);

    public Task<IReadOnlyList<LookupReference>> CompaniesAsync(string? search, CancellationToken cancellationToken) =>
        TakeAsync(
            Lookups<Company>(search).Select(l => new LookupReference(l.Id, l.NameEn, l.NameAr)), cancellationToken);

    public Task<IReadOnlyList<AssignmentTypeReference>> VehicleAssignmentTypesAsync(
        string? search, CancellationToken cancellationToken) =>
        TakeAsync(
            Lookups<VehicleAssignmentType>(search)
                .Select(l => new AssignmentTypeReference(l.Id, l.NameEn, l.NameAr, l.RequiresLastDay)),
            cancellationToken);

    public Task<IReadOnlyList<LookupReference>> ExpenseCategoryGroupsAsync(
        string? search, CancellationToken cancellationToken) =>
        TakeAsync(
            Lookups<ExpenseCategory>(search).Where(c => c.ParentId == null)
                .Select(c => new LookupReference(c.Id, c.NameEn, c.NameAr)),
            cancellationToken);

    private IQueryable<T> Lookups<T>(string? search) where T : Lookup =>
        db.Set<T>().Where(l => l.IsActive && (search == null || l.NameEn.Contains(search) || l.NameAr.Contains(search)))
            .OrderBy(l => l.NameEn);

    private static async Task<IReadOnlyList<T>> TakeAsync<T>(
        IQueryable<T> items, CancellationToken cancellationToken) =>
        await items.Take(MaxItems).ToListAsync(cancellationToken);
}
