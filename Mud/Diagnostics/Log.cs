using JitRealm.Mud.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Diagnostics;

/// <summary>
/// Driver-wide logging. Levels come from the "Logging" section of appsettings.json.
/// Game and CLI output is written to the console directly and does not go through here.
/// </summary>
public static class Log
{
    private static ILoggerFactory _factory = CreateFactory(null);

    /// <summary>
    /// Replace the default factory. Called once at startup.
    /// </summary>
    public static void Use(ILoggerFactory factory) => _factory = factory;

    public static ILogger For(string category) => _factory.CreateLogger(category);

    /// <summary>Console logging, and a file as well when <paramref name="file"/> is given.</summary>
    public static ILoggerFactory CreateFactory(IConfiguration? configuration, ServerLogSettings? file = null) =>
        LoggerFactory.Create(builder =>
        {
            if (configuration is not null)
                builder.AddConfiguration(configuration.GetSection("Logging"));

            if (file is { Enabled: true })
                builder.AddProvider(new FileLoggerProvider(DataPath.Resolve(file.Path), file.MaxMegabytes));

            builder.AddSimpleConsole(options =>
            {
                options.SingleLine = true;
                options.TimestampFormat = "HH:mm:ss ";
            });
        });
}
