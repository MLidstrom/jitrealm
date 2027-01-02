using System.Globalization;
using System.Text.RegularExpressions;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.AI;

/// <summary>What sort of row <see cref="NpcEvent"/> is, besides the kinds of happening.</summary>
public static class NpcEventKind
{
    public const string OwnSpeech = "own_speech";
    public const string OwnEmote = "own_emote";

    /// <summary>Anything else the NPC did itself.</summary>
    public const string Own = "own";
}

/// <summary>One line of what an NPC has seen, heard or done.</summary>
/// <param name="Text">The line as the NPC read it: "Mats says: hello", "You say: Morning."</param>
public sealed record NpcEvent(
    string NpcId,
    DateTimeOffset OccurredAt,
    string Kind,
    string? ActorName,
    string? TargetName,
    string? RoomId,
    string Text);

/// <summary>Where NPC histories are kept between runs.</summary>
public interface INpcEventStore
{
    Task AddAsync(NpcEvent entry, CancellationToken cancellationToken = default);

    /// <summary>The newest rows of every NPC since a time.</summary>
    Task<IReadOnlyList<NpcEvent>> LoadRecentAsync(int perNpc, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Delete rows that are too old, and the oldest of those over the limit. Returns how many.</summary>
    Task<int> PurgeAsync(DateTimeOffset olderThan, int maxPerNpc, CancellationToken cancellationToken = default);

    /// <summary>Delete every row where the player acts, is acted on or is named. Returns how many.</summary>
    Task<int> ErasePlayerAsync(string playerName, CancellationToken cancellationToken = default);
}

/// <summary>
/// What each LLM NPC has seen, heard and done, oldest first. The prompt reads it from memory; with a
/// memory system it is also written to the database, without one it lasts as long as the server.
/// </summary>
public sealed class NpcHistory(WorldState state)
{
    /// <summary>Rows kept in memory per NPC; the database keeps more.</summary>
    internal const int InMemoryPerNpc = 200;

    private const int DefaultDays = 7;

    // The same line again right away ("Botolf looks at Mats." five times) is one row
    private static readonly TimeSpan MergeWindow = TimeSpan.FromMinutes(1);

    private readonly Dictionary<string, List<NpcEvent>> _events = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _lock = new();

    public void Record(NpcEvent entry)
    {
        lock (_lock)
        {
            var list = ListFor(entry.NpcId);
            if (list.Count > 0 && list[^1] is var last && last.Text == entry.Text && last.Kind == entry.Kind
                && entry.OccurredAt - last.OccurredAt < MergeWindow)
                return;

            Append(list, entry);
        }

        state.MemorySystem?.TryEnqueueEvent(entry);
    }

    /// <summary>Rows held in memory, for all NPCs together.</summary>
    public int Count
    {
        get
        {
            lock (_lock)
                return _events.Values.Sum(l => l.Count);
        }
    }

    /// <summary>The NPCs that have a history.</summary>
    public IReadOnlyList<string> NpcIds()
    {
        lock (_lock)
            return _events.Keys.ToList();
    }

    /// <summary>The newest rows of an NPC that are not too old, oldest first.</summary>
    public IReadOnlyList<NpcEvent> Recent(string npcId, int max)
    {
        var since = Since();
        lock (_lock)
        {
            if (!_events.TryGetValue(npcId, out var list))
                return Array.Empty<NpcEvent>();

            return list.Where(e => e.OccurredAt >= since).TakeLast(max).ToList();
        }
    }

    /// <summary>Read the histories from the database. Called once when the game starts.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (state.MemorySystem is not { } memorySystem)
            return;

        try
        {
            var loaded = await memorySystem.Events.LoadRecentAsync(InMemoryPerNpc, Since(), cancellationToken);
            lock (_lock)
            {
                foreach (var entry in loaded.OrderBy(e => e.OccurredAt))
                    Append(ListFor(entry.NpcId), entry);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.For("Memory").LogError(ex, "Could not load NPC histories");
        }
    }

    /// <summary>
    /// Remove a player from every history, in memory and in the database. Returns how many rows
    /// were removed (the database's count when there is one).
    /// </summary>
    public async Task<int> ErasePlayerAsync(string playerName, CancellationToken cancellationToken = default)
    {
        var mention = NameMention(playerName);
        var removed = 0;
        lock (_lock)
        {
            foreach (var list in _events.Values)
                removed += list.RemoveAll(e => IsAbout(e, playerName, mention));
        }

        if (state.MemorySystem is not { } memorySystem)
            return removed;

        // What is still queued must be in the database before it can be deleted
        await memorySystem.FlushEventsAsync(cancellationToken);
        return await memorySystem.Events.ErasePlayerAsync(playerName, cancellationToken)
            + await memorySystem.NpcMemory.ErasePlayerAsync(playerName, cancellationToken);
    }

    /// <summary>Whether a name can be searched for: letters and digits only, as player names are.</summary>
    public static bool IsPlayerName(string name) => name.Length > 0 && name.All(char.IsLetterOrDigit);

    internal static Regex NameMention(string playerName) =>
        new($@"(?<!\w){Regex.Escape(playerName)}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool IsAbout(NpcEvent entry, string playerName, Regex mention) =>
        string.Equals(entry.ActorName, playerName, StringComparison.OrdinalIgnoreCase)
        || string.Equals(entry.TargetName, playerName, StringComparison.OrdinalIgnoreCase)
        || mention.IsMatch(entry.Text);

    /// <summary>
    /// When something happened, as told to an NPC: "today 20:06:16", "yesterday 18:42". The clock, not
    /// "a minute ago", so that lines close in time can be told apart.
    /// </summary>
    public static string When(DateTimeOffset at, DateTimeOffset now)
    {
        var then = at.ToLocalTime();
        var days = (now.ToLocalTime().Date - then.Date).Days;
        var clock = then.ToString("HH:mm", CultureInfo.InvariantCulture);
        return days switch
        {
            <= 0 => $"today {then.ToString("HH:mm:ss", CultureInfo.InvariantCulture)}",
            1 => $"yesterday {clock}",
            _ => $"{then.ToString("d MMM", CultureInfo.InvariantCulture)} {clock}"
        };
    }

    private DateTimeOffset Since()
    {
        var days = state.MemorySystem?.Retention.EventDays ?? DefaultDays;
        return days > 0 ? state.Clock.Now.AddDays(-days) : DateTimeOffset.MinValue;
    }

    private List<NpcEvent> ListFor(string npcId)
    {
        if (!_events.TryGetValue(npcId, out var list))
            _events[npcId] = list = new();
        return list;
    }

    private static void Append(List<NpcEvent> list, NpcEvent entry)
    {
        list.Add(entry);
        if (list.Count > InMemoryPerNpc)
            list.RemoveRange(0, list.Count - InMemoryPerNpc);
    }
}
