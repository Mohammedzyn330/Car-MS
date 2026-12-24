using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Files;
using Fems.Application.Vehicles;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fems.Api.Controllers;

[ApiController]
[Route("api/vehicles/{vehicleId:long}")]
public sealed class VehicleFilesController(IVehicleFileService service) : ControllerBase
{
    /// <summary>A little more than the largest size the admin can set, for the wrapping of the upload.</summary>
    private const int MaxRequestBytes = 27 * 1024 * 1024;

    [HttpPost("documents/{documentId:long}/file")]
    [RequirePermission(PermissionKeys.VehicleDocumentsManage)]
    [EnableRateLimiting(AuthenticationExtensions.UploadRateLimit)]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> SetDocumentFile(
        long vehicleId, long documentId, IFormFile file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        await service.SetDocumentFileAsync(
            vehicleId, documentId, new FileUpload(file.FileName, file.Length, content), cancellationToken);
        return NoContent();
    }

    [HttpGet("documents/{documentId:long}/file")]
    [RequirePermission(
        PermissionKeys.VehicleView, PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign,
        PermissionKeys.VehicleDocumentsManage)]
    public async Task<IActionResult> DocumentFile(long vehicleId, long documentId, CancellationToken cancellationToken) =>
        Send(await service.OpenDocumentFileAsync(vehicleId, documentId, cancellationToken));

    [HttpPost("photo")]
    [RequirePermission(PermissionKeys.VehicleManage)]
    [EnableRateLimiting(AuthenticationExtensions.UploadRateLimit)]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> SetPhoto(long vehicleId, IFormFile file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        await service.SetPhotoAsync(vehicleId, new FileUpload(file.FileName, file.Length, content), cancellationToken);
        return NoContent();
    }

    [HttpGet("photo")]
    [RequirePermission(
        PermissionKeys.VehicleView, PermissionKeys.VehicleManage, PermissionKeys.VehicleAssign,
        PermissionKeys.VehicleDocumentsManage)]
    public async Task<IActionResult> Photo(long vehicleId, CancellationToken cancellationToken) =>
        Send(await service.OpenPhotoAsync(vehicleId, cancellationToken));

    /// <summary>Always as a download, never kept by the browser or a proxy, and never guessed to be something else.</summary>
    private FileStreamResult Send(FileDownload file)
    {
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.Name);
    }
}
