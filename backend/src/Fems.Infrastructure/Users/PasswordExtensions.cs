using Fems.Application.Common;
using Fems.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace Fems.Infrastructure.Users;

internal static class PasswordExtensions
{
    /// <summary>Checks the password rules and returns the hash.</summary>
    /// <param name="field">The form field to correct when the password is too weak.</param>
    public static async Task<string> HashAsync(this UserManager<User> users, User user, string? password, string field)
    {
        foreach (var validator in users.PasswordValidators)
        {
            var result = await validator.ValidateAsync(users, user, password);
            if (!result.Succeeded) throw new RuleException(RuleCodes.WeakPassword, field);
        }

        return users.PasswordHasher.HashPassword(user, password!);
    }

    /// <summary>The user chose this password. A new stamp ends every session of the user. Does not save.</summary>
    public static async Task SetPasswordAsync(this UserManager<User> users, User user, string? password, string field)
    {
        user.PasswordHash = await users.HashAsync(user, password, field);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        // They know their password, so nobody has to replace it any more.
        user.ForgetPendingPassword();
    }
}
