using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Domain.Access;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Access;

/// <summary>
/// Only names the backup. Whether the backup may approve a request is checked when they approve it (Phase 3).
/// </summary>
public sealed class ApproverBackupService(FemsDbContext db, CompanyClock clock, IAccessService access)
    : UserDatedRecordService<ApproverBackup, ApproverBackupInput, ApproverBackupView>(db, clock, access)
{
    protected override (string Code, string Field) Overlap => (RuleCodes.BackupOverlaps, "validFrom");

    protected override Expression<Func<ApproverBackup, ApproverBackupView>> ToView
    {
        get
        {
            var today = Today;
            return r => new ApproverBackupView(
                r.Id,
                Db.Users.Where(u => u.Id == r.BackupUserId)
                    .Select(u => new Reference(u.Id, u.Employee == null ? u.Email : u.Employee.Name)).Single(),
                r.ValidFrom, r.ValidTo, r.EndedAt,
                r.EndedAt != null || r.ValidTo < today ? PeriodStatus.Ended
                    : r.ValidFrom > today ? PeriodStatus.Upcoming : PeriodStatus.Active,
                r.RowVersion);
        }
    }

    protected override IQueryable<ApproverBackup> OwnedBy(long ownerId) =>
        Db.Set<ApproverBackup>().Where(b => b.UserId == ownerId);

    protected override (DateOnly From, DateOnly? To) PeriodOf(ApproverBackupInput input) =>
        (input.ValidFrom, input.ValidTo);

    protected override async Task<ApproverBackup> CreateAsync(
        long ownerId, ApproverBackupInput input, CancellationToken cancellationToken)
    {
        if (input.BackupUserId == ownerId) throw new RuleException(RuleCodes.OwnBackup, "backupUserId");
        if (!await Db.Users.AnyAsync(u => u.Id == input.BackupUserId && u.IsActive, cancellationToken))
        {
            throw new RuleException(RuleCodes.UnknownReference, "backupUserId");
        }

        return new ApproverBackup
        {
            UserId = ownerId, BackupUserId = input.BackupUserId, ValidFrom = input.ValidFrom, ValidTo = input.ValidTo,
        };
    }

    /// <summary>One backup at a time, so it is always clear who approves.</summary>
    protected override IQueryable<ApproverBackup> Rivals(ApproverBackup record) => OwnedBy(record.UserId);
}
