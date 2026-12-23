using Fems.Application.Common;
using Fems.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace Fems.Infrastructure.Users;

internal static class PasswordExtensions
{
    /// <summary>Checks the password rules and sets the hash. A new stamp ends every session of the user. Does not save.</summary>
    /// <param name="field">The form field to correct when the password is too weak.</param>
    public static async Task SetPasswordAsync(this UserManager<User> users, User user, string? password, string field)
    {
        foreach (var validator in users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(users, user, password);
            if (!result.Succeeded) throw new RuleException(RuleCodes.WeakPassword, field);
        }

        user.PasswordHash = users.PasswordHasher.HashPassword(user, password!);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
    }
}
