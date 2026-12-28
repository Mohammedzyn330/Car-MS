using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Vehicles;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fems.Api.Controllers;

[ApiController]
[Route("api/vehicles/import")]
[RequirePermission(PermissionKeys.VehicleManage)] // The service also checks the permissions for employees and documents.
public sealed class VehicleImportController(IVehicleImportService service) : ControllerBase
{
    /// <param name="save">False only checks the file and says what it would add.</param>
    [HttpPost]
    [EnableRateLimiting(AuthenticationExtensions.UploadRateLimit)]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ActionResult<VehicleImportResult>> Import(
        IFormFile file, [FromQuery] bool save, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        return Ok(await service.ImportAsync(content, save, cancellationToken));
    }
}
