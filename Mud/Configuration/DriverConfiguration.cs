using Microsoft.Extensions.Configuration;

namespace JitRealm.Mud.Configuration;

/// <summary>
/// Where the driver's settings come from. Later sources win: appsettings.json, then the
/// optional appsettings.local.json (not in git; a developer's own settings, such as a local
/// LLM server), then environment variables with the prefix JITREALM_.
/// </summary>
internal static class DriverConfiguration
{
    public static IConfigurationRoot Build(string baseDir) =>
        new ConfigurationBuilder()
            .SetBasePath(baseDir)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: false)
            .AddEnvironmentVariables("JITREALM_")
            .Build();
}
