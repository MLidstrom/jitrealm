namespace JitRealm.Mud.Mailing;

/// <summary>
/// How much mail may be asked for in 24 hours: to one address, from one network address, and in all.
/// Counted in memory. Safe to call from any thread.
/// </summary>
public sealed class EmailQuota(int perAddress, int perSource, int total, Func<DateTimeOffset>? now = null)
{
    private static readonly TimeSpan Window = TimeSpan.FromDays(1);
    private const string All = "all";

    private readonly Dictionary<string, Queue<DateTimeOffset>> _taken = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> _now = now ?? (() => DateTimeOffset.UtcNow);

    /// <summary>Takes one of each, or none. Zero when it was taken, else how long to wait.</summary>
    public TimeSpan TryTake(string address, string? source)
    {
        lock (_taken)
        {
            var now = _now();
            foreach (var key in _taken.Keys.ToList())
            {
                var times = _taken[key];
                while (times.Count > 0 && now - times.Peek() >= Window)
                    times.Dequeue();
                if (times.Count == 0)
                    _taken.Remove(key);
            }

            var wanted = new List<(string Key, int Limit)> { (All, total), ("to " + address, perAddress) };
            if (source is not null)
                wanted.Add(("from " + source, perSource));

            var wait = wanted
                .Where(w => w.Limit > 0 && _taken.TryGetValue(w.Key, out var times) && times.Count >= w.Limit)
                .Select(w => Window - (now - _taken[w.Key].Peek()))
                .DefaultIfEmpty(TimeSpan.Zero)
                .Max();
            if (wait > TimeSpan.Zero)
                return wait;

            foreach (var (key, _) in wanted)
            {
                if (!_taken.TryGetValue(key, out var times))
                    _taken[key] = times = new Queue<DateTimeOffset>();
                times.Enqueue(now);
            }

            return TimeSpan.Zero;
        }
    }
}
