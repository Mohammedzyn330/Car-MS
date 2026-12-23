using Fems.Application.Access;
using Microsoft.AspNetCore.Authorization;

namespace Fems.Api.Authentication;

/// <summary>
/// The user needs this permission. For data that belongs to a branch or department, the endpoint must also
/// filter with <see cref="DataScopeExtensions.WhereInScope"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute(string permissionKey)
    : AuthorizeAttribute, IAuthorizationRequirement, IAuthorizationRequirementData
{
    public string PermissionKey { get; } = permissionKey;

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => [this];
}

public sealed class PermissionHandler(IAccessService access) : AuthorizationHandler<RequirePermissionAttribute>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, RequirePermissionAttribute requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true) return;

        var aborted = (context.Resource as HttpContext)?.RequestAborted ?? CancellationToken.None;
        if (await access.FindScopeAsync(requirement.PermissionKey, aborted) is not null) context.Succeed(requirement);
    }
}
