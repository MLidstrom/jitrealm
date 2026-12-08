using System.Text.RegularExpressions;

namespace JitRealm.Mud.AI;

/// <summary>
/// Short-term, in-memory record of what each NPC has just said and done,
/// used to stop NPCs from repeating themselves. Entries are removed when the NPC is destructed.
/// </summary>
public sealed class NpcRecentActions
{
    private const int MaxPerNpc = 10;

    private readonly Buffer _speech = new(TimeSpan.FromMinutes(5), similarityThreshold: 0.8);
    private readonly Buffer _emotes = new(TimeSpan.FromMinutes(3), similarityThreshold: 0.7);

    public bool IsSpeechTooSimilar(string npcId, string message) => _speech.IsTooSimilar(npcId, message);
    public void TrackSpeech(string npcId, string message) => _speech.Add(npcId, message);
    public IReadOnlyList<string> GetRecentSpeech(string npcId, int maxCount = 5) => _speech.Recent(npcId, maxCount);

    public bool IsEmoteTooSimilar(string npcId, string emote) => _emotes.IsTooSimilar(npcId, emote);
    public void TrackEmote(string npcId, string emote) => _emotes.Add(npcId, emote);

    /// <summary>
    /// Drop everything remembered about an NPC.
    /// </summary>
    public void Forget(string npcId)
    {
        _speech.Remove(npcId);
        _emotes.Remove(npcId);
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

    private sealed class Buffer(TimeSpan expiry, double similarityThreshold)
    {
        private readonly Dictionary<string, List<(DateTime Time, string Text)>> _entries =
            new(StringComparer.OrdinalIgnoreCase);
        private readonly object _lock = new();

        public bool IsTooSimilar(string npcId, string text)
        {
            var candidate = Normalize(text);
            if (candidate.Length == 0)
                return false;

            return Recent(npcId, MaxPerNpc)
                .Select(Normalize)
                .Any(old => old == candidate || Similarity(candidate, old) > similarityThreshold);
        }

        public void Add(string npcId, string text)
        {
            lock (_lock)
            {
                if (!_entries.TryGetValue(npcId, out var list))
                    _entries[npcId] = list = new();

                var cutoff = DateTime.UtcNow - expiry;
                list.RemoveAll(x => x.Time < cutoff);
                list.Add((DateTime.UtcNow, text));

                while (list.Count > MaxPerNpc)
                    list.RemoveAt(0);
            }
        }

        // Newest first
        public IReadOnlyList<string> Recent(string npcId, int maxCount)
        {
            lock (_lock)
            {
                if (!_entries.TryGetValue(npcId, out var list))
                    return Array.Empty<string>();

                var cutoff = DateTime.UtcNow - expiry;
                return list.AsEnumerable()
                    .Reverse()
                    .Where(x => x.Time >= cutoff)
                    .Take(maxCount)
                    .Select(x => x.Text)
                    .ToList();
            }
        }

        public void Remove(string npcId)
        {
            lock (_lock)
            {
                _entries.Remove(npcId);
            }
        }
    }
}
