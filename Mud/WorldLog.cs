using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud;

/// <summary>
/// Logging for world code, which is compiled without a reference to the logging library.
/// </summary>
public static class WorldLog
{
    public static void Debug(Exception ex, string message) => Log.For("World").LogDebug(ex, "{Message}", message);

    public static void Error(Exception ex, string message) => Log.For("World").LogError(ex, "{Message}", message);
}
