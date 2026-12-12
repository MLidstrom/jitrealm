using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud;

/// <summary>
/// Logging for world code, which is compiled without a reference to the logging library.
/// </summary>
public static class WorldLog
{
    /// <summary>Where the LLM debug log is written, when it is on (set at start-up).</summary>
    public static AI.LlmDebugLogger? LlmDebug { get; set; }

    /// <summary>A line in the LLM debug log, for world code that wants to explain a decision.</summary>
    public static void Note(string message) => LlmDebug?.Log(message);

    public static void Debug(Exception ex, string message) => Log.For("World").LogDebug(ex, "{Message}", message);

    public static void Error(Exception ex, string message) => Log.For("World").LogError(ex, "{Message}", message);
}
