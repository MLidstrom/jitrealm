using JitRealm.Mud.Configuration;

namespace JitRealm.Mud.Persistence;

/// <summary>
/// Says when a running game should save itself again.
/// </summary>
internal sealed class AutoSaveSchedule
{
    private readonly IClock _clock;
    private readonly TimeSpan? _interval;
    private DateTimeOffset _next;

    public AutoSaveSchedule(GameLoopSettings settings, IClock clock)
    {
        _clock = clock;
        if (settings.AutoSaveEnabled && settings.AutoSaveIntervalMinutes > 0)
            _interval = TimeSpan.FromMinutes(settings.AutoSaveIntervalMinutes);
        _next = clock.Now + (_interval ?? TimeSpan.Zero);
    }

    /// <summary>Save at the next opportunity, when something has just been written elsewhere.</summary>
    public void SaveSoon() => _next = _clock.Now;

    /// <summary>True when it is time to save; the next time is then one interval from now.</summary>
    public bool TakeDue()
    {
        if (_interval is not { } interval || _clock.Now < _next)
            return false;

        _next = _clock.Now + interval;
        return true;
    }
}
