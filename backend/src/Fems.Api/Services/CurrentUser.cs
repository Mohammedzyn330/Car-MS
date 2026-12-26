using Fems.Api.Authentication;
using Fems.Api.ErrorHandling;
using Fems.Application.Common;

namespace Fems.Api.Services;

public sealed class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    public long? UserId => http.HttpContext?.User.GetUserId();

    public string? IpAddress => http.HttpContext?.Connection.RemoteIpAddress is { } address
        ? (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString()
        : null;

    public string? CorrelationId => http.HttpContext is { } context ? SupportReference.Of(context) : null;
}
