using System.Net.Sockets;
using JitRealm.Mud.Configuration;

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
        if (await ServerIsRunningAsync(settings.Server.Port))
        {
            Console.WriteLine($"A server is listening on port {settings.Server.Port}. Stop it first.");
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
