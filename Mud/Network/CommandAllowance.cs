namespace JitRealm.Mud.Network;

/// <summary>How many lines a connection may have run now: a burst of twenty, then five a second.</summary>
public sealed class CommandAllowance(Func<long>? milliseconds = null)
{
    private const double PerSecond = 5;
    private const double Burst = 20;

    private readonly Func<long> _now = milliseconds ?? (() => Environment.TickCount64);
    private double _left = Burst;
    private long? _refilledAt;

    public bool CanRun
    {
        get
        {
            var now = _now();
            _left = Math.Min(Burst, _left + (now - (_refilledAt ?? now)) / 1000.0 * PerSecond);
            _refilledAt = now;
            return _left >= 1;
        }
    }

    public void Spend() => _left--;
}
