using Fems.Application.Common;

namespace Fems.Api.Services;

/// <summary>Nobody can sign in yet. Task 1.3 (login) reads the user from the session here.</summary>
public sealed class CurrentUser : ICurrentUser
{
    public long? UserId => null;
}
