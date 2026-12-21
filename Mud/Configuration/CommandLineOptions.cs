namespace JitRealm.Mud.Configuration;

/// <summary>
/// Command line flags that take a value.
/// </summary>
public static class CommandLineOptions
{
    /// <summary>
    /// Apply the port and bind address to the settings and return the auto-login credentials.
    /// A flag that has no usable value is reported through <paramref name="warn"/> and ignored.
    /// </summary>
    public static (string? Player, string? Password) Apply(string[] args, DriverSettings settings, Action<string> warn)
    {
        string? player = null;
        string? password = null;

        for (var i = 0; i < args.Length; i++)
        {
            var flag = args[i];
            if (flag == "--web")
            {
                settings.Web.Enabled = true;
                continue;
            }
            if (flag is not ("--web-port" or "--port" or "-p" or "--bind" or "-b" or "--player" or "-u" or "--password" or "-pw"))
                continue;

            if (i + 1 >= args.Length)
            {
                warn($"Warning: {flag} needs a value and was ignored.");
                break;
            }

            var value = args[++i];
            if (flag is "--player" or "-u")
                player = value;
            else if (flag is "--password" or "-pw")
                password = value;
            else if (flag is "--bind" or "-b")
                settings.Server.BindAddress = value;
            else if (int.TryParse(value, out var port) && port is > 0 and <= 65535)
            {
                if (flag == "--web-port")
                    settings.Web.Port = port;
                else
                    settings.Server.Port = port;
            }
            else
                warn($"Warning: '{value}' is not a valid port. Using {(flag == "--web-port" ? settings.Web.Port : settings.Server.Port)}.");
        }

        return (player, password);
    }
}
