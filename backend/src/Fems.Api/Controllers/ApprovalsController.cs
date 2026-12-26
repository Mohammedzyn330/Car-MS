using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Approvals;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

[ApiController]
[Route("api/approvals")]
[RequirePermission(PermissionKeys.ExpenseApprove)]
public sealed class ApprovalsController(IApprovalService approvals) : ControllerBase
{
    [HttpGet("{requestId:long}")]
    public async Task<ActionResult<ApprovalView>> Get(long requestId, CancellationToken cancellationToken) =>
        Ok(await approvals.GetAsync(requestId, cancellationToken));

    [HttpPost("{requestId:long}/decisions")]
    public async Task<ActionResult<ApprovalView>> Decide(
        long requestId, DecisionInput input, CancellationToken cancellationToken) =>
        Ok(await approvals.DecideAsync(requestId, input, cancellationToken));
}
