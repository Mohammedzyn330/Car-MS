using System.ComponentModel.DataAnnotations;

namespace Fems.Api.DTOs;

public sealed record LoginRequest(
    [Required, MaxLength(256)] string Email,
    [Required, MaxLength(256)] string Password);

public sealed record LanguageRequest([Required, RegularExpression("^(en|ar)$")] string Language);

public sealed record ChangePasswordRequest(
    [Required, MaxLength(256)] string CurrentPassword,
    [Required, MaxLength(256)] string NewPassword);
