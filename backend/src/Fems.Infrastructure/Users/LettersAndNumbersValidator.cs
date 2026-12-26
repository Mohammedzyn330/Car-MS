using Fems.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace Fems.Infrastructure.Users;

/// <summary>A password needs letters and numbers (decision Q34). Arabic letters and digits count too.</summary>
public sealed class LettersAndNumbersValidator : IPasswordValidator<User>
{
    public const string ErrorCode = "PasswordNeedsLettersAndNumbers";

    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user, string? password) =>
        Task.FromResult(password is not null && password.Any(char.IsLetter) && password.Any(char.IsDigit)
            ? IdentityResult.Success
            : IdentityResult.Failed(new IdentityError
            {
                Code = ErrorCode,
                Description = "The password must have both letters and numbers.",
            }));
}
