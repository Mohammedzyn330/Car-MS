using Fems.Application.Organization;
using Fems.Domain.Organization;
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

    public Task<IReadOnlyList<Reference>> EmployeesAsync(string? search, CancellationToken cancellationToken) =>
        TakeAsync(
            db.Set<Employee>()
                .Where(e => e.EmploymentStatus != EmploymentStatus.Left
                    && (search == null || e.Name.Contains(search) || e.EmployeeNo.Contains(search)))
                .OrderBy(e => e.Name).Select(e => new Reference(e.Id, e.Name + " (" + e.EmployeeNo + ")")),
            cancellationToken);

    private static async Task<IReadOnlyList<Reference>> TakeAsync(
        IQueryable<Reference> items, CancellationToken cancellationToken) =>
        await items.Take(MaxItems).ToListAsync(cancellationToken);
}
