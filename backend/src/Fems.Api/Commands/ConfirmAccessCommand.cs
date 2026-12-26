using Fems.Application.Access;

namespace Fems.Api.Commands;

/// <summary>
/// Confirms the important roles and the new password that wait for a user, from the server's command line. Only for
/// when no second admin can sign in (decision Q47). The activity log shows it as done by the system.
/// </summary>
public static class ConfirmAccessCommand
{
    public const string Name = "confirm-access";

    public static async Task<int> RunAsync(IServiceProvider services, string email)
    {
        await using var scope = services.CreateAsyncScope();
        var confirmed = await scope.ServiceProvider.GetRequiredService<IAccessConfirmationService>()
            .ConfirmFromServerAsync(email, CancellationToken.None);
        if (confirmed is null or [])
        {
            Console.Error.WriteLine(confirmed is null ? $"There is no user {email}." : $"Nothing waits for {email}.");
            return 1;
        }

        Console.WriteLine($"Confirmed for {email}: {string.Join(", ", confirmed)}.");
        return 0;
    }
}
