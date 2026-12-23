using Fems.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

/// <summary>Records with dates that belong to one owner. The route of the class that inherits it needs {ownerId}.</summary>
[ApiController]
public abstract class DatedRecordController<TInput, TView>(IDatedRecordService<TInput, TView> service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TView>>> List(long ownerId, CancellationToken cancellationToken) =>
        Ok(await service.ListAsync(ownerId, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<TView>> Add(long ownerId, TInput input, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await service.AddAsync(ownerId, input, cancellationToken));

    [HttpPut("{id:long}/end")]
    public async Task<ActionResult<TView>> ChangeEnd(
        long ownerId, long id, PeriodEndInput input, CancellationToken cancellationToken) =>
        Ok(await service.ChangeEndAsync(ownerId, id, input, cancellationToken));
}
