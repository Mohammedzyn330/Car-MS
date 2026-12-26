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

public sealed class VehicleDocumentService(FemsDbContext db, VehicleAccess vehicles, CompanyClock clock)
    : IVehicleDocumentService
{
    public async Task<IReadOnlyList<VehicleDocumentView>> ListAsync(long vehicleId, CancellationToken cancellationToken)
    {
        await vehicles.EnsureVisibleAsync(vehicleId, cancellationToken);
        return await OfVehicle(vehicleId)
            .OrderByDescending(d => d.IsCurrent).ThenBy(d => d.Type).ThenBy(d => d.Name)
            .ThenByDescending(d => d.ExpiryDate).ThenByDescending(d => d.Id)
            .Select(ToView()).ToListAsync(cancellationToken);
    }

    public async Task<VehicleDocumentView> AddAsync(
        long vehicleId, VehicleDocumentInput input, CancellationToken cancellationToken)
    {
        await vehicles.EnsureEditableAsync(vehicleId, PermissionKeys.VehicleDocumentsManage, cancellationToken);
        var document = new VehicleDocument { VehicleId = vehicleId };
        await ApplyAsync(document, input, cancellationToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await vehicles.LockAsync(vehicleId, cancellationToken);
        var replaced = await OfVehicle(vehicleId).SingleOrDefaultAsync(
            d => d.IsCurrent && d.Type == document.Type && d.Name == document.Name, cancellationToken);
        if (replaced is not null)
        {
            if (document.ExpiryDate <= replaced.ExpiryDate) throw new RuleException(RuleCodes.RenewalNotLater, "expiryDate");
            replaced.IsCurrent = false;
            await db.SaveOrExplainAsync(cancellationToken); // First, because only one of a kind may be current.
        }

        db.Add(document);
        await db.SaveOrExplainAsync(cancellationToken);
        var view = await ViewAsync(document.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return view;
    }

    public async Task<VehicleDocumentView> CorrectAsync(
        long vehicleId, long id, VehicleDocumentInput input, CancellationToken cancellationToken)
    {
        await vehicles.EnsureEditableAsync(vehicleId, PermissionKeys.VehicleDocumentsManage, cancellationToken);
        var document = await OfVehicle(vehicleId).SingleOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new NotFoundException();
        if (!document.IsCurrent) throw new RuleException(RuleCodes.AlreadyEnded);
        db.Entry(document).Property(d => d.RowVersion).OriginalValue =
            input.RowVersion ?? throw new RuleException(RuleCodes.ChangedBySomeoneElse);
        await ApplyAsync(document, input, cancellationToken);
        await db.SaveOrExplainAsync(cancellationToken);
        return await ViewAsync(id, cancellationToken);
    }

    private async Task ApplyAsync(VehicleDocument document, VehicleDocumentInput input, CancellationToken cancellationToken)
    {
        var name = input.Type == VehicleDocumentType.Other ? Text.Clean(input.Name) : null;
        if (input.Type == VehicleDocumentType.Other && name is null)
        {
            throw new RuleException(RuleCodes.DocumentNameNeeded, "name");
        }

        if (input.IssueDate > clock.Today) throw new RuleException(RuleCodes.DateInFuture, "issueDate");
        if (input.ExpiryDate < input.IssueDate) throw new RuleException(RuleCodes.EndBeforeStart, "expiryDate");
        if (input.ResponsibleEmployeeId is { } employeeId && employeeId != document.ResponsibleEmployeeId
            && !await db.Set<Employee>().AnyAsync(
                e => e.Id == employeeId && e.EmploymentStatus != EmploymentStatus.Left, cancellationToken))
        {
            throw new RuleException(RuleCodes.UnknownReference, "responsibleEmployeeId");
        }

        document.Type = input.Type!.Value;
        document.Name = name;
        document.Provider = Text.Clean(input.Provider);
        document.Reference = Text.Clean(input.Reference);
        document.IssueDate = input.IssueDate;
        document.ExpiryDate = input.ExpiryDate!.Value;
        document.ResponsibleEmployeeId = input.ResponsibleEmployeeId;
    }

    private IQueryable<VehicleDocument> OfVehicle(long vehicleId) =>
        db.Set<VehicleDocument>().Where(d => d.VehicleId == vehicleId);

    private Task<VehicleDocumentView> ViewAsync(long id, CancellationToken cancellationToken) =>
        db.Set<VehicleDocument>().Where(d => d.Id == id).Select(ToView()).SingleAsync(cancellationToken);

    private Expression<Func<VehicleDocument, VehicleDocumentView>> ToView()
    {
        var today = clock.Today;
        return d => new VehicleDocumentView(
            d.Id, d.Type, d.Name, d.Provider, d.Reference, d.IssueDate, d.ExpiryDate,
            d.ResponsibleEmployee == null ? null : new Reference(d.ResponsibleEmployee.Id, d.ResponsibleEmployee.Name),
            !d.IsCurrent ? VehicleDocumentStatus.Replaced
                : d.ExpiryDate < today ? VehicleDocumentStatus.Expired : VehicleDocumentStatus.Valid,
            d.File == null ? null : d.File.OriginalName, d.RowVersion);
    }
}
