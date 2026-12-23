using System.ComponentModel.DataAnnotations;

namespace Fems.Api.DTOs;

public sealed record LoginRequest(
    [Required, MaxLength(256)] string Email,
    [Required, MaxLength(256)] string Password);
