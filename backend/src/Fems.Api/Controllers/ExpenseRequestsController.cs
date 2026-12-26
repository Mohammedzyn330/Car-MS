using Fems.Api.Authentication;
using Fems.Application.Access;
using Fems.Application.Expenses;
using Fems.Application.Files;
using Fems.Domain.Expenses;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Fems.Api.Controllers;

[ApiController]
[Route("api/expense-requests")]
public sealed class ExpenseRequestsController(IExpenseRequestService service) : ControllerBase
{
    private const int MaxRequestBytes = 27 * 1024 * 1024;

    [HttpGet]
    [RequirePermission(PermissionKeys.ExpenseViewOwn, PermissionKeys.ExpenseCreate)]
    public async Task<ActionResult<IReadOnlyList<ExpenseRequestView>>> List(CancellationToken cancellationToken) =>
        Ok(await service.ListAsync(cancellationToken));

    [HttpGet("{id:long}")]
    [RequirePermission(PermissionKeys.ExpenseViewOwn, PermissionKeys.ExpenseCreate)]
    public async Task<ActionResult<ExpenseRequestView>> Get(long id, CancellationToken cancellationToken) =>
        Ok(await service.GetAsync(id, cancellationToken));

    [HttpGet("choices")]
    [RequirePermission(PermissionKeys.ExpenseCreate)]
    public async Task<ActionResult<ExpenseChoices>> Choices(CancellationToken cancellationToken) =>
        Ok(await service.ChoicesAsync(cancellationToken));

    [HttpPost]
    [RequirePermission(PermissionKeys.ExpenseCreate)]
    public async Task<ActionResult<ExpenseRequestView>> Create(
        ExpenseRequestInput input, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await service.CreateAsync(input, cancellationToken));

    [HttpPut("{id:long}")]
    [RequirePermission(PermissionKeys.ExpenseCreate)]
    public async Task<ActionResult<ExpenseRequestView>> Update(
        long id, ExpenseRequestInput input, CancellationToken cancellationToken) =>
        Ok(await service.UpdateAsync(id, input, cancellationToken));

    [HttpPost("{id:long}/submit")]
    [RequirePermission(PermissionKeys.ExpenseCreate)]
    public async Task<ActionResult<ExpenseRequestView>> Submit(
        long id, RowVersionInput input, CancellationToken cancellationToken) =>
        Ok(await service.SubmitAsync(id, input.RowVersion!, cancellationToken));

    [HttpPost("{id:long}/answer")]
    [RequirePermission(PermissionKeys.ExpenseCreate)]
    public async Task<ActionResult<ExpenseRequestView>> Answer(
        long id, AnswerInput input, CancellationToken cancellationToken) =>
        Ok(await service.AnswerAsync(id, input, cancellationToken));

    [HttpGet("{id:long}/versions")]
    [RequirePermission(PermissionKeys.ExpenseViewOwn, PermissionKeys.ExpenseCreate)]
    public async Task<ActionResult<IReadOnlyList<EarlierVersion>>> Versions(
        long id, CancellationToken cancellationToken) =>
        Ok(await service.EarlierVersionsAsync(id, cancellationToken));

    [HttpPost("{id:long}/delete")]
    [RequirePermission(PermissionKeys.ExpenseCreate)]
    public async Task<IActionResult> Delete(long id, RowVersionInput input, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, input.RowVersion!, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:long}/attachments")]
    [RequirePermission(PermissionKeys.ExpenseCreate)]
    [EnableRateLimiting(AuthenticationExtensions.UploadRateLimit)]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<ActionResult<ExpenseRequestView>> Attach(
        long id, [FromQuery] AttachmentKind kind, IFormFile file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        return Ok(await service.AttachAsync(
            id, kind, new FileUpload(file.FileName, file.Length, content), cancellationToken));
    }

    [HttpPost("{id:long}/attachments/{attachmentId:long}/remove")]
    [RequirePermission(PermissionKeys.ExpenseCreate)]
    public async Task<ActionResult<ExpenseRequestView>> Remove(
        long id, long attachmentId, CancellationToken cancellationToken) =>
        Ok(await service.RemoveAttachmentAsync(id, attachmentId, cancellationToken));

    [HttpGet("{id:long}/attachments/{attachmentId:long}")]
    [RequirePermission(PermissionKeys.ExpenseViewOwn, PermissionKeys.ExpenseCreate)]
    public async Task<IActionResult> Attachment(long id, long attachmentId, CancellationToken cancellationToken)
    {
        var file = await service.OpenAttachmentAsync(id, attachmentId, cancellationToken);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(file.Content, file.ContentType, file.Name);
    }
}
