using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Access;
using Fems.Domain.Organization;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Access;

public sealed class UserRoleService(
    FemsDbContext db, CompanyClock clock, IAccessService access, AdminGuard guard, ICurrentUser currentUser)
    : UserDatedRecordService<UserRoleAssignment, UserRoleInput, UserRoleView>(db, clock, access)
{
    protected override (string Code, string Field) Overlap => (RuleCodes.AlreadyHasRole, "roleId");

    protected override Expression<Func<UserRoleAssignment, UserRoleView>> ToView
    {
        get
        {
            var today = Today;
            return r => new UserRoleView(
                r.Id,
                Db.Roles.Where(role => role.Id == r.RoleId).Select(role => new Reference(role.Id, role.Name)).Single(),
                r.ScopeType,
                Db.Set<Branch>().Where(b => b.Id == r.BranchId).Select(b => new Reference(b.Id, b.Name)).SingleOrDefault(),
                Db.Set<Department>().Where(d => d.Id == r.DepartmentId)
                    .Select(d => new Reference(d.Id, d.Name)).SingleOrDefault(),
                r.ValidFrom, r.ValidTo, r.EndedAt,
                r.EndedAt != null || r.ValidTo < today ? PeriodStatus.Ended
                    : r.ValidFrom > today ? PeriodStatus.Upcoming : PeriodStatus.Active,
                r.Confirmation, r.RowVersion);
        }
    }

    protected override IQueryable<UserRoleAssignment> OwnedBy(long ownerId) =>
        Db.UserRoleAssignments.Where(r => r.UserId == ownerId);

    protected override (DateOnly From, DateOnly? To) PeriodOf(UserRoleInput input) => (input.ValidFrom, input.ValidTo);

    protected override async Task<UserRoleAssignment> CreateAsync(
        long ownerId, UserRoleInput input, CancellationToken cancellationToken)
    {
        if (ownerId == currentUser.UserId) throw new RuleException(RuleCodes.OwnRole, "roleId"); // Decision Q41.
        if (!await Db.Roles.AnyAsync(r => r.Id == input.RoleId && r.IsActive, cancellationToken))
        {
            throw new RuleException(RuleCodes.UnknownReference, "roleId");
        }

        var needsBranch = input.ScopeType == ScopeType.Branch;
        var needsDepartment = input.ScopeType == ScopeType.Department;
        if (needsBranch && !await Db.Set<Branch>().AnyAsync(b => b.Id == input.BranchId && b.IsActive, cancellationToken))
        {
            throw new RuleException(RuleCodes.UnknownReference, "branchId");
        }

        if (needsDepartment
            && !await Db.Set<Department>().AnyAsync(d => d.Id == input.DepartmentId && d.IsActive, cancellationToken))
        {
            throw new RuleException(RuleCodes.UnknownReference, "departmentId");
        }

        return new UserRoleAssignment
        {
            UserId = ownerId,
            RoleId = input.RoleId,
            ScopeType = input.ScopeType,
            BranchId = needsBranch ? input.BranchId : null,
            DepartmentId = needsDepartment ? input.DepartmentId : null,
            ValidFrom = input.ValidFrom,
            ValidTo = input.ValidTo,
            Confirmation = await Db.IsImportantAsync(input.RoleId, cancellationToken) ? AccessConfirmation.Waiting : null,
        };
    }

    protected override IQueryable<UserRoleAssignment> Rivals(UserRoleAssignment record) => OwnedBy(record.UserId).Where(r =>
        r.RoleId == record.RoleId && r.ScopeType == record.ScopeType
        && r.BranchId == record.BranchId && r.DepartmentId == record.DepartmentId);

    protected override async Task SaveAsync(CancellationToken cancellationToken)
    {
        await RefuseLongerRoleAsync(cancellationToken);
        await using var transaction = await Db.Database.BeginTransactionAsync(cancellationToken);
        await guard.RememberAsync(cancellationToken);
        await base.SaveAsync(cancellationToken);
        await guard.EnsureAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// A later last day gives the role again, so it needs another admin too (decision Q41). An important role that
    /// lasts longer needs a second admin (decision Q47): it has to be given again.
    /// </summary>
    private async Task RefuseLongerRoleAsync(CancellationToken cancellationToken)
    {
        foreach (var record in Db.ChangeTracker.Entries<UserRoleAssignment>())
        {
            var lastDay = record.Property(r => r.ValidTo);
            var isLonger = record.State == EntityState.Modified
                && lastDay.OriginalValue is { } before && !(lastDay.CurrentValue <= before);
            if (!isLonger) continue;

            if (record.Entity.UserId == currentUser.UserId) throw new RuleException(RuleCodes.OwnRole, "validTo");
            if (await Db.IsImportantAsync(record.Entity.RoleId, cancellationToken))
            {
                throw new RuleException(RuleCodes.GiveRoleAgain, "validTo");
            }
        }
    }
}
