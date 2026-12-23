using Fems.Application.Users;
using Fems.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Fems.Infrastructure.Users;

public static class UsersExtensions
{
    /// <summary>User accounts and password checks. Needs AuthSettings and the database.</summary>
    public static IServiceCollection AddFemsUsers(this IServiceCollection services)
    {
        services.AddIdentityCore<User>()
            .AddUserStore<UserStore>()
            .AddPasswordValidator<LettersAndNumbersValidator>();

        services.AddOptions<IdentityOptions>().Configure<IOptions<AuthSettings>>((identity, auth) =>
        {
            identity.User.RequireUniqueEmail = true;
            identity.User.AllowedUserNameCharacters = ""; // The user name is the email, which is checked as an email.

            identity.Password.RequiredLength = auth.Value.PasswordMinLength;
            identity.Password.RequireDigit = false; // LettersAndNumbersValidator checks this.
            identity.Password.RequireLowercase = false;
            identity.Password.RequireUppercase = false;
            identity.Password.RequireNonAlphanumeric = false;

            identity.Lockout.MaxFailedAccessAttempts = auth.Value.MaxFailedAttempts;
            identity.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(auth.Value.LockoutMinutes);
        });
        services.AddOptions<PasswordHasherOptions>().Configure<IOptions<AuthSettings>>((hasher, auth) =>
            hasher.IterationCount = auth.Value.PasswordHashIterations);

        return services.AddScoped<ILoginService, LoginService>();
    }
}
