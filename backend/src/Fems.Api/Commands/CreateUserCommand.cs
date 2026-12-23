using System.Text;
using Fems.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace Fems.Api.Commands;

/// <summary>
/// Creates a user from the server's command line. Needed for the first account,
/// because nobody can sign in to create it. The password is typed in, never passed as an argument.
/// </summary>
public static class CreateUserCommand
{
    public const string Name = "create-user";

    public static async Task<int> RunAsync(IServiceProvider services, string email)
    {
        var password = ReadPassword("Password: ");
        if (!Console.IsInputRedirected && ReadPassword("Password again: ") != password)
        {
            Console.Error.WriteLine("The two passwords are different. Nothing was created.");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        var result = await users.CreateAsync(new User { Email = email.Trim() }, password);
        if (result.Succeeded)
        {
            Console.WriteLine($"Created {email}.");
            return 0;
        }

        // The user name is the email, so a duplicate would be reported twice.
        foreach (var error in result.Errors.Where(e => e.Code != nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            Console.Error.WriteLine(error.Description);
        }

        return 1;
    }

    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";

        var password = new StringBuilder();
        while (Console.ReadKey(intercept: true) is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace) password.Length = Math.Max(0, password.Length - 1);
            else if (!char.IsControl(key.KeyChar)) password.Append(key.KeyChar);
        }

        Console.WriteLine();
        return password.ToString();
    }
}
