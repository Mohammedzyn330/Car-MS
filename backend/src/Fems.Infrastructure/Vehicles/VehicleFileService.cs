using Fems.Application.Access;
using Fems.Application.Common;
using Fems.Application.Files;
using Fems.Application.Vehicles;
using Fems.Domain.Vehicles;
using Fems.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Fems.Infrastructure.Vehicles;

/// <summary>The files of vehicles. Whoever may see or change the record may do the same with its file.</summary>
public sealed class VehicleFileService(FemsDbContext db, VehicleAccess vehicles, IFileStore files) : IVehicleFileService
{
    public async Task SetDocumentFileAsync(
        long vehicleId, long documentId, FileUpload upload, CancellationToken cancellationToken)
    {
        await vehicles.EnsureEditableAsync(vehicleId, PermissionKeys.VehicleDocumentsManage, cancellationToken);
        var document = await FindDocumentAsync(vehicleId, documentId, cancellationToken);
        if (!document.IsCurrent) throw new RuleException(RuleCodes.AlreadyEnded); // The history stays as it is.

        document.FileId = (await files.AddAsync(upload, FileType.Documents, cancellationToken)).Id;
        await db.SaveOrExplainAsync(cancellationToken);
    }

    public async Task<FileDownload> OpenDocumentFileAsync(
        long vehicleId, long documentId, CancellationToken cancellationToken)
    {
        await vehicles.EnsureVisibleAsync(vehicleId, cancellationToken);
        var document = await FindDocumentAsync(vehicleId, documentId, cancellationToken);
        var plate = await db.Set<Vehicle>().Where(v => v.Id == vehicleId).Select(v => v.PlateNumber)
            .SingleAsync(cancellationToken);
        return await files.OpenAndLogAsync(
            document.FileId ?? throw new NotFoundException(), document, $"{plate} · {document.Type}", cancellationToken);
    }

    public async Task SetPhotoAsync(long vehicleId, FileUpload upload, CancellationToken cancellationToken)
    {
        await vehicles.EnsureEditableAsync(vehicleId, PermissionKeys.VehicleManage, cancellationToken);
        var vehicle = await db.Set<Vehicle>().SingleAsync(v => v.Id == vehicleId, cancellationToken);
        vehicle.PhotoFileId = (await files.AddAsync(upload, FileType.Pictures, cancellationToken)).Id;
        await db.SaveOrExplainAsync(cancellationToken);
    }

    public async Task<FileDownload> OpenPhotoAsync(long vehicleId, CancellationToken cancellationToken)
    {
        await vehicles.EnsureVisibleAsync(vehicleId, cancellationToken);
        var fileId = await db.Set<Vehicle>().Where(v => v.Id == vehicleId).Select(v => v.PhotoFileId)
            .SingleAsync(cancellationToken);
        return await files.OpenAsync(fileId ?? throw new NotFoundException(), cancellationToken);
    }

    private async Task<VehicleDocument> FindDocumentAsync(
        long vehicleId, long documentId, CancellationToken cancellationToken) =>
        await db.Set<VehicleDocument>().SingleOrDefaultAsync(
            d => d.Id == documentId && d.VehicleId == vehicleId, cancellationToken)
        ?? throw new NotFoundException();
}
