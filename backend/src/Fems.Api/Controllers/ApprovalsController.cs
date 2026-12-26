using Fems.Api.Authentication;
using Fems.Application.Access;
using System.ComponentModel.DataAnnotations;
using Fems.Application.Approvals;
using Fems.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Fems.Api.Controllers;

[ApiController]
[Route("api/approvals")]
[RequirePermission(PermissionKeys.ExpenseApprove)]
public sealed class ApprovalsController(IApprovalService approvals) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApprovalItem>>> Waiting(CancellationToken cancellationToken) =>
        Ok(await approvals.WaitingAsync(cancellationToken));

    [HttpGet("decided")]
    public async Task<ActionResult<PagedResult<ApprovalItem>>> Decided(
        CancellationToken cancellationToken, [FromQuery, Range(1, 100_000)] int page = 1) =>
        Ok(await approvals.DecidedAsync(page, cancellationToken));

    [HttpGet("{requestId:long}/attachments/{attachmentId:long}")]
    public async Task<IActionResult> Attachment(
        long requestId, long attachmentId, CancellationToken cancellationToken)
    {
        var file = await approvals.OpenAttachmentAsync(requestId, attachmentId, cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.Name);
    }

    [HttpGet("{requestId:long}")]
    public async Task<ActionResult<ApprovalView>> Get(long requestId, CancellationToken cancellationToken) =>
        Ok(await approvals.GetAsync(requestId, cancellationToken));

    [HttpPost("{requestId:long}/decisions")]
    public async Task<ActionResult<ApprovalView>> Decide(
        long requestId, DecisionInput input, CancellationToken cancellationToken) =>
        Ok(await approvals.DecideAsync(requestId, input, cancellationToken));
}
