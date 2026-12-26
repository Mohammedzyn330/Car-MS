namespace Fems.Api.DTOs;

/// <param name="Name">The name of the employee. Null for an account that is not a person.</param>
/// <param name="Roles">For the profile page only. Permissions decide what the user may do.</param>
/// <param name="Permissions">For the menu only. The server checks every request itself.</param>
/// <param name="MustChangePassword">The user has a temporary password. Until they change it they have no permissions.</param>
/// <param name="Language">"en" or "ar". Null until the user chooses, and then the first page asks.</param>
/// <param name="IdleMinutes">The session ends after this many minutes without activity.</param>
public sealed record SessionResponse(
    string Email, string? Name, int IdleMinutes, bool MustChangePassword, string? Language,
    IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);
