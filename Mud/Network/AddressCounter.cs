using System.Net;

namespace JitRealm.Mud.Network;

/// <summary>
/// Counts open connections per address, so that one address cannot take every place. Connections
/// from this machine are not counted: a proxy in front of the server makes everyone look like that.
/// </summary>
public sealed class AddressCounter(int limit)
{
    private readonly Dictionary<string, int> _open = new();

    public static bool Counts(string? address) =>
        IPAddress.TryParse(address, out var ip) && !IPAddress.IsLoopback(ip);

    /// <summary>Takes a place for the address; false when it already has as many as allowed.</summary>
    public bool TryAdd(string? address)
    {
        if (limit <= 0 || !Counts(address))
            return true;

        lock (_open)
        {
            var count = _open.GetValueOrDefault(address!);
            if (count >= limit)
                return false;

            _open[address!] = count + 1;
            return true;
        }
    }

    /// <summary>Gives back a place taken with <see cref="TryAdd"/>.</summary>
    public void Remove(string? address)
    {
        if (limit <= 0 || !Counts(address))
            return;

        lock (_open)
        {
            if (_open.GetValueOrDefault(address!) <= 1)
                _open.Remove(address!);
            else
                _open[address!]--;
        }
    }
}
