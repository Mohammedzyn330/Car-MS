using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Approvals;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

[ApiController]
[Route("api/approval-workflows")]
[RequirePermission(PermissionKeys.AdminWorkflowsManage)]
public sealed class ApprovalWorkflowsController(IWorkflowService workflows) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WorkflowView>>> List(CancellationToken cancellationToken) =>
        Ok(await workflows.ListAsync(cancellationToken));

    [HttpGet("choices")]
    public async Task<ActionResult<WorkflowChoices>> Choices(CancellationToken cancellationToken) =>
        Ok(await workflows.ChoicesAsync(cancellationToken));

    [HttpPost]
    public async Task<ActionResult<WorkflowView>> Create(WorkflowInput input, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await workflows.CreateAsync(input, cancellationToken));

    [HttpPut("{id:long}")]
    public async Task<ActionResult<WorkflowView>> Change(
        long id, WorkflowInput input, CancellationToken cancellationToken) =>
        Ok(await workflows.ChangeAsync(id, input, cancellationToken));
}
