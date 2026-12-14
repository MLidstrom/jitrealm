using System.Text.Json;

namespace JitRealm.Mud.Social;

/// <summary>One report from a player to the wizards.</summary>
public sealed record PlayerReport(DateTime Time, string Reporter, string? About, string Text);

/// <summary>
/// Reports from players, kept in a file (one JSON line each) so that wizards can read them later.
/// A player can send one report every <see cref="MinSecondsBetween"/> seconds.
/// </summary>
public sealed class ReportLog
{
    public const int MinSecondsBetween = 30;
    public const int MaxLength = 500;

    private readonly string _path;
    private readonly object _lock = new();
    private readonly Dictionary<string, DateTime> _lastByReporter = new(StringComparer.OrdinalIgnoreCase);

    public ReportLog(string saveDirectory)
    {
        _path = Path.Combine(saveDirectory, "reports.jsonl");
    }

    /// <summary>Store a report. False when the reporter has sent one too recently.</summary>
    public bool TryAdd(PlayerReport report)
    {
        lock (_lock)
        {
            if (_lastByReporter.TryGetValue(report.Reporter, out var last) &&
                (report.Time - last).TotalSeconds < MinSecondsBetween)
                return false;

            _lastByReporter[report.Reporter] = report.Time;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            File.AppendAllText(_path, JsonSerializer.Serialize(report) + "\n");
            return true;
        }
    }

    /// <summary>The newest reports, oldest of them first.</summary>
    public IReadOnlyList<PlayerReport> Recent(int count)
    {
        lock (_lock)
        {
            if (!File.Exists(_path)) return Array.Empty<PlayerReport>();

            var reports = new List<PlayerReport>();
            foreach (var line in File.ReadLines(_path).TakeLast(count))
            {
                try
                {
                    if (JsonSerializer.Deserialize<PlayerReport>(line) is { } report) reports.Add(report);
                }
                catch (JsonException) { }
            }
            return reports;
        }
    }
}
