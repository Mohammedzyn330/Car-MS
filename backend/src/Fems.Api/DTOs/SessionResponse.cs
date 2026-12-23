namespace Fems.Api.DTOs;

/// <param name="Permissions">For the menu only. The server checks every request itself.</param>
/// <param name="IdleMinutes">The session ends after this many minutes without activity.</param>
public sealed record SessionResponse(string Email, int IdleMinutes, IReadOnlyList<string> Permissions);
