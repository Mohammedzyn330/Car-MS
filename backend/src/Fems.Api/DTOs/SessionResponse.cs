namespace Fems.Api.DTOs;

/// <param name="IdleMinutes">The session ends after this many minutes without activity.</param>
public sealed record SessionResponse(string Email, int IdleMinutes);
