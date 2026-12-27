using JitRealm.Mud.Players;

namespace JitRealm.Mud.Social;

/// <summary>
/// The board of the village: who has spent the most time here, who has come the farthest, and who has lived here
/// longest. Built from the account files, so it counts players who are away too. No fights, no kill lists.
/// Time played is saved at logout, so a player who is in now counts up to their last visit.
/// </summary>
public sealed class HallOfFame
{
    public const int Rows = 5;

    public static readonly LocalCommandInfo Command = new(
        "fame",
        new[] { "hall" },
        "fame",
        "Read the board of the longest-staying, farthest-come and oldest residents of the village");

    private readonly PlayerAccountService _accounts;

    // The board is read from every account file, and anyone can ask for it at any time
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(60);
    private IReadOnlyList<string>? _board;
    private DateTime _builtAt;

    private readonly bool _levels;

    public HallOfFame(PlayerAccountService accounts, bool levels = true)
    {
        _accounts = accounts;
        _levels = levels;
    }

    public async Task<IReadOnlyList<string>> BuildAsync()
    {
        var entries = new List<(string Name, TimeSpan Played, int Level, DateTimeOffset Since)>();
        foreach (var name in _accounts.AllNames())
        {
            var data = await _accounts.LoadPlayerDataAsync(name);
            if (data is null || data.IsWizard) continue;

            var played = data.State.TryGetValue("total_playtime", out var t) && t.TryGetInt64(out var ticks)
                ? TimeSpan.FromTicks(Math.Max(0, ticks)) : TimeSpan.Zero;
            var level = data.State.TryGetValue("level", out var l) && l.TryGetInt32(out var lv) ? lv : 1;
            entries.Add((data.Name, played, level, data.CreatedAt));
        }

        var lines = new List<string> { "=== Hall of Fame of Millbrook ===" };
        if (entries.Count == 0)
        {
            lines.Add("The board is bare. Be the first.");
            return lines;
        }

        lines.Add("Longest time in Millbrook:");
        lines.AddRange(entries.Where(e => e.Played > TimeSpan.Zero).OrderByDescending(e => e.Played).ThenBy(e => e.Name)
            .Take(Rows).Select((e, i) => $"  {i + 1}. {e.Name} - {Format(e.Played)}"));

        if (_levels)
        {
            lines.Add("Farthest come:");
            lines.AddRange(entries.OrderByDescending(e => e.Level).ThenBy(e => e.Since).ThenBy(e => e.Name)
                .Take(Rows).Select((e, i) => $"  {i + 1}. {e.Name} - level {e.Level}"));
        }

        lines.Add("Oldest residents:");
        lines.AddRange(entries.OrderBy(e => e.Since).ThenBy(e => e.Name)
            .Take(Rows).Select((e, i) => $"  {i + 1}. {e.Name} - since {e.Since:yyyy-MM-dd}"));

        return lines;
    }

    public async Task RunAsync(Action<string> output)
    {
        if (_board is null || DateTime.UtcNow - _builtAt > CacheFor)
        {
            _board = await BuildAsync();
            _builtAt = DateTime.UtcNow;
        }

        foreach (var line in _board)
            output(line);
    }

    private static string Format(TimeSpan span) =>
        span.TotalHours >= 1 ? $"{(int)span.TotalHours} h {span.Minutes} min" : $"{Math.Max(1, (int)span.TotalMinutes)} min";
}
