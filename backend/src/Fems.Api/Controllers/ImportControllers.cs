using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Imports;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fems.Api.Controllers;

[ApiController]
[Route("api/employees/import")]
[RequirePermission(PermissionKeys.AdminMastersManage)] // The service also checks the rest.
public sealed class EmployeeImportController(IEmployeeImportService service) : ControllerBase
{
    /// <param name="save">False only checks the file and says what it would change.</param>
    [HttpPost]
    [EnableRateLimiting(AuthenticationExtensions.UploadRateLimit)]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ActionResult<EmployeeImportResult>> Import(
        IFormFile file, [FromQuery] bool save, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        return Ok(await service.ImportAsync(content, save, cancellationToken));
    }
}

[ApiController]
[Route("api/vehicles/import")]
[RequirePermission(PermissionKeys.VehicleManage)] // The service also checks the permission for documents.
public sealed class TammImportController(ITammImportService service) : ControllerBase
{
    /// <param name="save">False only checks the file and says what it would change.</param>
    [HttpPost]
    [EnableRateLimiting(AuthenticationExtensions.UploadRateLimit)]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ActionResult<TammImportResult>> Import(
        IFormFile file, [FromQuery] TammImportChoices choices, [FromQuery] bool save, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        return Ok(await service.ImportAsync(content, choices, save, cancellationToken));
    }
}
