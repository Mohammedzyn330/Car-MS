using Fems.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

/// <summary>
/// The four endpoints every kind of master data has. The class that inherits it names the permission to view;
/// the service also checks the permission to change and the user's data scope.
/// </summary>
[ApiController]
public abstract class MasterDataController<TInput, TView>(IMasterDataService<TInput, TView> service) : ControllerBase
    where TInput : IMasterDataInput
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<TView>>> List([FromQuery] ListQuery query, CancellationToken cancellationToken) =>
        Ok(await service.ListAsync(query, cancellationToken));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<TView>> Get(long id, CancellationToken cancellationToken) =>
        Ok(await service.GetAsync(id, cancellationToken));

    [HttpPost]
    public async Task<ActionResult<TView>> Create(TInput input, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await service.CreateAsync(input, cancellationToken));

    [HttpPut("{id:long}")]
    public async Task<ActionResult<TView>> Update(long id, TInput input, CancellationToken cancellationToken) =>
        Ok(await service.UpdateAsync(id, input, cancellationToken));
}
