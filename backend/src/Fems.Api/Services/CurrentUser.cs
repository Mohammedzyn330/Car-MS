using Fems.Api.Authentication;
using Fems.Application.Common;

namespace Fems.Api.Services;

public sealed class CurrentUser(IHttpContextAccessor http) : ICurrentUser
{
    public long? UserId => http.HttpContext?.User.GetUserId();
}
