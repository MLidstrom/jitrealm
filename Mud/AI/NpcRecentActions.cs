using System.Text.RegularExpressions;

namespace JitRealm.Mud.AI;

/// <summary>
/// What each NPC has just said and done, read from its history, used to stop NPCs from
/// repeating themselves.
/// </summary>
public sealed class NpcRecentActions(WorldState state)
{
    private const int MaxPerNpc = 10;

    private static readonly TimeSpan SpeechWindow = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan EmoteWindow = TimeSpan.FromMinutes(3);

    public bool IsSpeechTooSimilar(string npcId, string message) =>
        IsTooSimilar(message, GetRecentSpeech(npcId, MaxPerNpc), similarityThreshold: 0.8);

    public bool IsEmoteTooSimilar(string npcId, string emote) =>
        IsTooSimilar(emote, Recent(npcId, NpcEventKind.OwnEmote, EmoteWindow, MaxPerNpc), similarityThreshold: 0.7);

    /// <summary>What the NPC has said lately, newest first.</summary>
    public IReadOnlyList<string> GetRecentSpeech(string npcId, int maxCount = 5) =>
        Recent(npcId, NpcEventKind.OwnSpeech, SpeechWindow, maxCount);

    private IReadOnlyList<string> Recent(string npcId, string kind, TimeSpan window, int maxCount)
    {
        var since = state.Clock.Now - window;
        return state.History.Recent(npcId, NpcHistory.InMemoryPerNpc)
            .Where(e => e.Kind == kind && e.OccurredAt >= since)
            .Reverse()
            .Take(maxCount)
            .Select(e => Words(e.Text))
            .ToList();
    }

    // "You say: Morning." and "You tell Lily: Morning." are both "Morning."
    private static string Words(string line)
    {
        var colon = line.IndexOf(": ", StringComparison.Ordinal);
        return colon < 0 ? line : line[(colon + 2)..];
    }

    private static bool IsTooSimilar(string text, IReadOnlyList<string> earlier, double similarityThreshold)
    {
        var candidate = Normalize(text);
        if (candidate.Length == 0)
            return false;

        return earlier.Select(Normalize)
            .Any(old => old == candidate || Similarity(candidate, old) > similarityThreshold);
    }

    private static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var letters = new string(text.ToLowerInvariant()
            .Where(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))
            .ToArray());

        return Regex.Replace(letters, @"\s+", " ").Trim();
    }

    // Jaccard similarity on words
    private static double Similarity(string first, string second)
    {
        var words1 = new HashSet<string>(first.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var words2 = new HashSet<string>(second.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        if (words1.Count == 0 || words2.Count == 0)
            return 0;

        return (double)words1.Intersect(words2).Count() / words1.Union(words2).Count();
    }
}
