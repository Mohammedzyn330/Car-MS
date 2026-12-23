namespace Fems.Api.DTOs;

/// <param name="Permissions">For the menu only. The server checks every request itself.</param>
/// <param name="MustChangePassword">The user has a temporary password. Until they change it they have no permissions.</param>
/// <param name="IdleMinutes">The session ends after this many minutes without activity.</param>
public sealed record SessionResponse(string Email, int IdleMinutes, bool MustChangePassword, IReadOnlyList<string> Permissions);
