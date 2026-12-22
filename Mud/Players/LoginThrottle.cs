namespace JitRealm.Mud.Players;

/// <summary>
/// Slows down password guessing: after too many failed logins from one source within a window,
/// that source is refused for a while, whether or not the next password is right.
/// </summary>
public sealed class LoginThrottle
{
    private sealed class Entry
    {
        public int Failures;
        public DateTimeOffset WindowStart;
        public DateTimeOffset? BlockedUntil;
    }

    private const int PruneThreshold = 1000;

    private readonly object _lock = new();
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _maxFailures;
    private readonly TimeSpan _window;
    private readonly TimeSpan _lockout;
    private readonly Func<DateTimeOffset> _now;

    public LoginThrottle(
        int maxFailures = 5,
        TimeSpan? window = null,
        TimeSpan? lockout = null,
        Func<DateTimeOffset>? now = null)
    {
        _maxFailures = maxFailures;
        _window = window ?? TimeSpan.FromMinutes(10);
        _lockout = lockout ?? TimeSpan.FromMinutes(5);
        _now = now ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// True while <paramref name="source"/> (usually an address) is refused.
    /// </summary>
    public bool IsBlocked(string source)
    {
        lock (_lock)
        {
            if (!_entries.TryGetValue(source, out var entry))
                return false;

            var now = _now();
            if (entry.BlockedUntil is { } until)
            {
                if (until > now)
                    return true;

                _entries.Remove(source); // the lockout is over
                return false;
            }

            return false;
        }
    }

    /// <summary>How long <paramref name="source"/> is still refused; zero when it is not.</summary>
    public TimeSpan BlockedFor(string source)
    {
        lock (_lock)
        {
            if (_entries.TryGetValue(source, out var entry) && entry.BlockedUntil is { } until && until > _now())
                return until - _now();

            return TimeSpan.Zero;
        }
    }

    public void RecordFailure(string source)
    {
        lock (_lock)
        {
            var now = _now();
            Prune(now);

            if (!_entries.TryGetValue(source, out var entry) || now - entry.WindowStart > _window)
            {
                entry = new Entry { WindowStart = now };
                _entries[source] = entry;
            }

            entry.Failures++;
            if (entry.Failures >= _maxFailures)
                entry.BlockedUntil = now + _lockout;
        }
    }

    public void RecordSuccess(string source)
    {
        lock (_lock)
        {
            _entries.Remove(source);
        }
    }

    private void Prune(DateTimeOffset now)
    {
        if (_entries.Count < PruneThreshold)
            return;

        foreach (var key in _entries
                     .Where(e => e.Value.BlockedUntil is { } until ? until <= now : now - e.Value.WindowStart > _window)
                     .Select(e => e.Key)
                     .ToList())
        {
            _entries.Remove(key);
        }
    }
}
