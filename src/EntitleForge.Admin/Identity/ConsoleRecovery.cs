namespace EntitleForge.Admin.Identity;

/// <summary>
/// <c>EntitleForge.Admin --reset-admin &lt;user&gt;</c>: for when every Administrator is locked out or the password is lost.
/// Run it on the admin machine with access to the data folder: on Linux as the account that runs EntitleForge Admin, on
/// Windows from an elevated prompt. It doesn't use the key ring, so on Windows it needn't be the service's account.
/// </summary>
internal static class ConsoleRecovery
{
    /// <summary>
    /// Asks for a new password on the console, then creates or resets the Administrator account.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <param name="userName">The account to create or reset.</param>
    /// <returns>The process exit code: 0 on success, 1 on failure.</returns>
    public static async Task<int> ResetAdministratorAsync(IServiceProvider services, string userName)
    {
        Console.WriteLine($"Create or reset the Administrator account '{userName}'.");
        var password = ReadPassword("New password (at least 12 characters): ");
        if (password != ReadPassword("Repeat it: "))
        {
            Console.Error.WriteLine("The passwords don't match. Nothing was changed.");
            return 1;
        }
        try
        {
            await using var scope = services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<UserAdminService>().ResetAdministratorAsync(userName, password);
            Console.WriteLine($"Done. '{userName}' is an enabled Administrator. Their open sessions were signed out.");
            return 0;
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static string ReadPassword(string prompt)
    {
        Console.Write(prompt);
        if (Console.IsInputRedirected)
        {
            return Console.ReadLine() ?? "";
        }

        var chars = new List<char>();
        while (true)
        {
            var k = Console.ReadKey(intercept: true);
            if (k.Key == ConsoleKey.Enter)
            {
                break;
            }

            if (k.Key == ConsoleKey.Backspace)
            {
                if (chars.Count > 0)
                {
                    chars.RemoveAt(chars.Count - 1);
                }
            }
            else if (!char.IsControl(k.KeyChar))
            {
                chars.Add(k.KeyChar);
            }
        }
        Console.WriteLine();
        return new string([.. chars]);
    }
}
