using System.Diagnostics;
using System.Globalization;
using System.Runtime.Loader;
using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Diagnostics;

/// <summary>Memory, disk and database use of the running game.</summary>
public sealed record UsageSnapshot(
    long WorkingSetBytes,
    long ManagedBytes,
    TimeSpan Uptime,
    int Threads,
    int Blueprints,
    int Instances,
    int CompiledVersions,
    int HistoryRows,
    long SaveBytes,
    long PlayerBytes,
    long WorldBytes,
    long LlmLogBytes,
    long? FreeDiskBytes,
    DatabaseUsage? Database,
    string? DatabaseProblem);

/// <summary>
/// Measures what the game takes, for the usage command and for a line in save/usage.log now and
/// then, so that growth can be followed over time.
/// </summary>
public sealed class UsageReport
{
    private const long MaxLogBytes = 1024 * 1024;

    private readonly WorldState _state;
    private readonly string _saveDir;
    private readonly string _playersDir;
    private readonly string _worldDir;
    private readonly string _llmLogPath;
    private readonly TimeSpan? _interval;
    private DateTimeOffset _next;

    public UsageReport(WorldState state, DriverSettings settings, string worldDir)
    {
        _state = state;
        _worldDir = worldDir;
        _saveDir = DataPath.Resolve(settings.Paths.SaveDirectory);
        _playersDir = DataPath.Resolve(settings.Paths.PlayersDirectory);
        _llmLogPath = DataPath.Resolve(string.IsNullOrWhiteSpace(settings.Llm.DebugLogPath) ? "llm_debug.log" : settings.Llm.DebugLogPath);
        if (settings.Performance.UsageLogIntervalMinutes > 0)
            _interval = TimeSpan.FromMinutes(settings.Performance.UsageLogIntervalMinutes);
        _next = state.Clock.Now; // one line when the game starts, to compare with
    }

    public string LogPath => Path.Combine(_saveDir, "usage.log");

    /// <summary>Write the line if it is time. Call on the game loop; it does not wait for the database.</summary>
    public void Tick()
    {
        if (_interval is not { } interval || _state.Clock.Now < _next)
            return;

        _next = _state.Clock.Now + interval;
        _ = WriteLogAsync();
    }

    public async Task<UsageSnapshot> MeasureAsync()
    {
        using var process = Process.GetCurrentProcess();
        var working = process.WorkingSet64;
        var uptime = DateTime.Now - process.StartTime;
        var threads = process.Threads.Count;

        DatabaseUsage? database = null;
        string? problem = null;
        if (_state.MemorySystem is { } memorySystem)
        {
            try
            {
                database = await memorySystem.GetDatabaseUsageAsync();
            }
            catch (Exception ex)
            {
                Log.For("Usage").LogWarning(ex, "Could not read the database size");
                problem = ex.Message;
            }
        }

        return new UsageSnapshot(
            working,
            GC.GetTotalMemory(forceFullCollection: false),
            uptime,
            threads,
            _state.Objects?.BlueprintCount ?? 0,
            _state.Objects?.InstanceCount ?? 0,
            // A reloaded file leaves its old version here until it has been collected
            AssemblyLoadContext.All.Count(c => c.Name?.StartsWith("ALC_", StringComparison.Ordinal) == true),
            _state.History.Count,
            SizeOf(_saveDir),
            SizeOf(_playersDir),
            SizeOf(_worldDir),
            FileSize(_llmLogPath) + FileSize(_llmLogPath + ".1"),
            FreeSpace(_saveDir),
            database,
            problem);
    }

    public static string Describe(UsageSnapshot usage)
    {
        var lines = new List<string>
        {
            "=== Usage ===",
            $"Memory: {Size(usage.WorkingSetBytes)} (managed {Size(usage.ManagedBytes)}), running {Duration(usage.Uptime)}, {usage.Threads} threads",
            $"World: {usage.Blueprints} blueprints, {usage.Instances} instances, {usage.CompiledVersions} compiled versions in memory",
            $"NPC history rows in memory: {usage.HistoryRows}",
            $"Disk: saves {Size(usage.SaveBytes)}, players {Size(usage.PlayerBytes)}, World {Size(usage.WorldBytes)}, LLM log {Size(usage.LlmLogBytes)}"
                + (usage.FreeDiskBytes is { } free ? $"; {Size(free)} free" : "")
        };

        if (usage.Database is { } database)
        {
            lines.Add($"Database {database.Name}: {Size(database.Bytes)}");
            foreach (var table in database.Tables)
                lines.Add($"  {table.Name,-16} {Size(table.Bytes),9} {table.Rows,8} rows");
            if (database.MemoriesWithoutEmbedding is { } memories)
                lines.Add($"Without embedding: {memories} memories, {database.KnowledgeWithoutEmbedding ?? 0} knowledge entries");
        }
        else
        {
            lines.Add(usage.DatabaseProblem is null ? "Database: not in use" : $"Database: cannot be read ({usage.DatabaseProblem})");
        }

        return string.Join("\n", lines);
    }

    /// <summary>One line for the log.</summary>
    public static string Line(DateTimeOffset at, UsageSnapshot usage)
    {
        var line = string.Create(CultureInfo.InvariantCulture,
            $"{at.ToLocalTime():yyyy-MM-dd HH:mm} memory={Size(usage.WorkingSetBytes)} managed={Size(usage.ManagedBytes)} blueprints={usage.Blueprints} instances={usage.Instances} compiled={usage.CompiledVersions} history={usage.HistoryRows} saves={Size(usage.SaveBytes)} players={Size(usage.PlayerBytes)} world={Size(usage.WorldBytes)} llmlog={Size(usage.LlmLogBytes)}");
        if (usage.FreeDiskBytes is { } free)
            line += $" free={Size(free)}";
        if (usage.Database is { } database)
            line += $" db={Size(database.Bytes)} " + string.Join(" ", database.Tables.Select(t => $"{t.Name}={t.Rows}"));
        return line.Replace(" B ", "B ").Replace(" kB", "kB").Replace(" MB", "MB").Replace(" GB", "GB");
    }

    internal async Task WriteLogAsync()
    {
        try
        {
            var line = Line(_state.Clock.Now, await MeasureAsync());
            Directory.CreateDirectory(_saveDir);
            if (FileSize(LogPath) > MaxLogBytes)
                File.Move(LogPath, LogPath + ".1", overwrite: true);
            File.AppendAllText(LogPath, line + Environment.NewLine);
        }
        catch (Exception ex)
        {
            Log.For("Usage").LogWarning(ex, "Could not write the usage log");
        }
    }

    public static string Size(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:0} kB"),
        < 1024L * 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024):0.0} MB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024 * 1024):0.0} GB")
    };

    private static string Duration(TimeSpan time) =>
        time.TotalHours >= 24 ? $"{(int)time.TotalDays} d {time.Hours} h"
        : time.TotalHours >= 1 ? $"{(int)time.TotalHours} h {time.Minutes} min"
        : $"{(int)time.TotalMinutes} min";

    private static long FileSize(string path)
    {
        var file = new FileInfo(path);
        return file.Exists ? file.Length : 0;
    }

    // Files can come and go while they are counted; what cannot be read counts as nothing
    private static long SizeOf(string directory)
    {
        try
        {
            return Directory.Exists(directory)
                ? new DirectoryInfo(directory)
                    .EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                    .Sum(f => f.Length)
                : 0;
        }
        catch (IOException)
        {
            return 0;
        }
    }

    private static long? FreeSpace(string directory)
    {
        try
        {
            var root = Path.GetPathRoot(directory);
            return string.IsNullOrEmpty(root) ? null : new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
