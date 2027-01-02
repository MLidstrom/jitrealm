using System.Net.Sockets;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Mailing;

namespace JitRealm.Mud.Players;

/// <summary>
/// <c>--set-password &lt;player&gt;</c>: change an account's password from the console.
/// The password is read without echo, so it never appears on screen or on the command line.
/// </summary>
public static class PasswordTool
{
    public static async Task<int> RunAsync(string playerName, DriverSettings settings)
    {
        if (Console.IsInputRedirected)
        {
            Console.WriteLine("--set-password needs a terminal to read the password from.");
            return 1;
        }

        // A running server would later save its copy of the account over the new password
        if (await ServerIsRunningAsync(settings.Server.Port) || await ServerIsRunningAsync(settings.Web.Port))
        {
            Console.WriteLine("The server is running. Stop it first.");
            return 1;
        }

        var accounts = new PlayerAccountService(settings);
        if (!await accounts.PlayerExistsAsync(playerName))
        {
            Console.WriteLine($"There is no player named '{playerName}'.");
            return 1;
        }

        var password = ReadHidden("New password: ");
        var error = PlayerAccountService.ValidatePassword(password);
        if (error is not null)
        {
            Console.WriteLine(error);
            return 1;
        }

        if (password != ReadHidden("Repeat the password: "))
        {
            Console.WriteLine("The passwords differ. Nothing was changed.");
            return 1;
        }

        await accounts.SetPasswordAsync(playerName, password);
        Console.WriteLine($"Password changed for '{playerName}'.");
        return 0;
    }

    /// <summary>
    /// <c>--set-email &lt;player&gt; &lt;address&gt;</c>: give an account an address without a mail to confirm it, for
    /// whoever runs the server: a player who has lost the old one, or a character played by a program.
    /// </summary>
    public static async Task<int> SetEmailAsync(string playerName, string email, DriverSettings settings)
    {
        if (EmailAddress.Normalize(email) is not { } address)
        {
            Console.WriteLine("That is not an email address.");
            return 1;
        }

        var accounts = new PlayerAccountService(settings);
        if (!await accounts.PlayerExistsAsync(playerName))
        {
            Console.WriteLine($"There is no player named '{playerName}'.");
            return 1;
        }

        // Another process than the server, which would not see the two locks that guard an account
        if (await ServerIsRunningAsync(settings.Server.Port) || await ServerIsRunningAsync(settings.Web.Port))
        {
            Console.WriteLine("The server is running. Stop it first.");
            return 1;
        }

        if (!await accounts.SetEmailAsync(playerName, address))
        {
            Console.WriteLine("That address belongs to another player.");
            return 1;
        }

        Console.WriteLine($"'{playerName}' now logs in with the address.");
        return 0;
    }

    private static async Task<bool> ServerIsRunningAsync(int port)
    {
        try
        {
            using var client = new TcpClient();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
            await client.ConnectAsync("127.0.0.1", port, timeout.Token);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static string ReadHidden(string prompt)
    {
        Console.Write(prompt);
        var text = new System.Text.StringBuilder();

        while (Console.ReadKey(intercept: true) is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                if (text.Length > 0)
                    text.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                text.Append(key.KeyChar);
            }
        }

        Console.WriteLine();
        return text.ToString();
    }
}
