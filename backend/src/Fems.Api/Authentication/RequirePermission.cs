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

/// <summary>
/// Gets the access service only when it is needed. ASP.NET creates this handler for public endpoints too,
/// and those must also work without the database.
/// </summary>
public sealed class PermissionHandler : AuthorizationHandler<RequirePermissionAttribute>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, RequirePermissionAttribute requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true || context.Resource is not HttpContext http) return;

        var access = http.RequestServices.GetRequiredService<IAccessService>();
        if (await access.FindScopeAsync(requirement.PermissionKey, http.RequestAborted) is not null)
        {
            context.Succeed(requirement);
        }
    }
}
