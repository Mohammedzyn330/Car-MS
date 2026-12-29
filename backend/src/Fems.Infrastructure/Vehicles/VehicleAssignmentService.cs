using System.Linq.Expressions;
using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Organization;
using Fems.Application.Vehicles;
using Fems.Domain.Organization;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.MasterData;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Vehicles;

public sealed class VehicleAssignmentService(FemsDbContext db, CompanyClock clock, VehicleAccess vehicles)
    : DatedRecordService<VehicleAssignment, VehicleAssignmentInput, VehicleAssignmentView>(db, clock)
{
    protected override (string Code, string Field) Overlap => (RuleCodes.AlreadyAssigned, "employeeId");

    protected override Expression<Func<VehicleAssignment, VehicleAssignmentView>> ToView
    {
        get
        {
            var today = Today;
            return a => new VehicleAssignmentView(
                a.Id,
                new Reference(a.Employee!.Id, a.Employee.Name),
                new AssignmentTypeReference(
                    a.AssignmentType!.Id, a.AssignmentType.NameEn, a.AssignmentType.NameAr, a.AssignmentType.RequiresLastDay),
                a.IsPrimary, a.Remarks, a.ValidFrom, a.ValidTo, a.EndedAt,
                a.EndedAt != null || a.ValidTo < today ? PeriodStatus.Ended
                    : a.ValidFrom > today ? PeriodStatus.Upcoming : PeriodStatus.Active,
                a.RowVersion);
        }
    }

    public override Task<VehicleAssignmentView> AddAsync(
        long ownerId, VehicleAssignmentInput input, CancellationToken cancellationToken) =>
        InLockAsync(ownerId, () => base.AddAsync(ownerId, input, cancellationToken), cancellationToken);

    public override Task<VehicleAssignmentView> ChangeEndAsync(
        long ownerId, long id, PeriodEndInput input, CancellationToken cancellationToken) =>
        InLockAsync(ownerId, () => base.ChangeEndAsync(ownerId, id, input, cancellationToken), cancellationToken);

    /// <summary>
    /// For someone who just ended the main driver of this vehicle: until the new one is there, the vehicle is in no
    /// branch, so the check of the scope would refuse it. The caller has checked and locked the vehicle.
    /// </summary>
    internal Task AddAfterCheckAsync(long vehicleId, VehicleAssignmentInput input, CancellationToken cancellationToken) =>
        AddCheckedAsync(vehicleId, input, cancellationToken);

    protected override Task CheckOwnerAsync(long ownerId, CancellationToken cancellationToken) =>
        vehicles.EnsureEditableAsync(ownerId, PermissionKeys.VehicleAssign, cancellationToken);

    protected override IQueryable<VehicleAssignment> OwnedBy(long ownerId) =>
        Db.Set<VehicleAssignment>().Where(a => a.VehicleId == ownerId);

    protected override (DateOnly From, DateOnly? To) PeriodOf(VehicleAssignmentInput input) =>
        (input.ValidFrom!.Value, input.ValidTo);

    /// <summary>Someone may write down later who already has the vehicle, but must say why it is late.</summary>
    protected override void CheckStart(VehicleAssignmentInput input, DateOnly from)
    {
        if (from < Today && string.IsNullOrWhiteSpace(input.Remarks))
        {
            throw new RuleException(RuleCodes.LateEntryReason, "remarks");
        }
    }

    protected override async Task<VehicleAssignment> CreateAsync(
        long ownerId, VehicleAssignmentInput input, CancellationToken cancellationToken)
    {
        var status = await Db.Set<Vehicle>().Where(v => v.Id == ownerId).Select(v => v.Status).SingleAsync(cancellationToken);
        if (status is VehicleStatus.Inactive or VehicleStatus.Disposed)
        {
            throw new RuleException(RuleCodes.VehicleNotInUse);
        }

        if (!await Db.Set<Employee>().AnyAsync(
            e => e.Id == input.EmployeeId && e.EmploymentStatus != EmploymentStatus.Left, cancellationToken))
        {
            throw new RuleException(RuleCodes.UnknownReference, "employeeId");
        }

        if (!await Db.Set<VehicleAssignmentType>().AnyAsync(
            t => t.Id == input.AssignmentTypeId && t.IsActive, cancellationToken))
        {
            throw new RuleException(RuleCodes.UnknownReference, "assignmentTypeId");
        }

        return new VehicleAssignment
        {
            VehicleId = ownerId, EmployeeId = input.EmployeeId, AssignmentTypeId = input.AssignmentTypeId,
            IsPrimary = input.IsPrimary, Remarks = Text.Clean(input.Remarks), ValidFrom = input.ValidFrom!.Value, ValidTo = input.ValidTo,
        };
    }

    /// <summary>Several employees may share the vehicle, but not twice the same one.</summary>
    protected override IQueryable<VehicleAssignment> Rivals(VehicleAssignment record) =>
        OwnedBy(record.VehicleId).Where(a => a.EmployeeId == record.EmployeeId);

    protected override async Task CheckRulesAsync(VehicleAssignment record, CancellationToken cancellationToken)
    {
        if (record.ValidTo is null && await Db.Set<VehicleAssignmentType>().AnyAsync(
            t => t.Id == record.AssignmentTypeId && t.RequiresLastDay, cancellationToken))
        {
            throw new RuleException(RuleCodes.LastDayNeeded, "validTo");
        }

        await base.CheckRulesAsync(record, cancellationToken);

        if (record.IsPrimary && await OverlapsAsync(
            OwnedBy(record.VehicleId).Where(a => a.IsPrimary), record, cancellationToken))
        {
            throw new RuleException(RuleCodes.AlreadyHasMainUser, "isPrimary");
        }
    }

    private async Task<VehicleAssignmentView> InLockAsync(
        long vehicleId, Func<Task<VehicleAssignmentView>> change, CancellationToken cancellationToken)
    {
        await using var transaction = await Db.BeginOrJoinAsync(cancellationToken);
        await vehicles.LockAsync(vehicleId, cancellationToken);
        var view = await change();
        await transaction.CommitAsync(cancellationToken);
        return view;
    }
}
