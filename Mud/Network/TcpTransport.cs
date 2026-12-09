using System.Net;
using System.Net.Sockets;

namespace JitRealm.Mud.Network;

/// <summary>
/// A plain TCP connection carrying the telnet protocol.
/// </summary>
public sealed class TcpTransport : ISessionTransport
{
    private readonly TcpClient _client;

    public TcpTransport(TcpClient client)
    {
        _client = client;
        Stream = client.GetStream();
    }

    public bool IsConnected => _client.Connected;

    public int Available => _client.Connected ? _client.Available : 0;

    public Stream Stream { get; }

    public string? RemoteAddress => (_client.Client?.RemoteEndPoint as IPEndPoint)?.Address.ToString();

    public bool SpeaksTelnet => true;

    // Telnet reports window size through NAWS, which the session reads itself.
    public event Action<int, int>? WindowSizeChanged
    {
        add { }
        remove { }
    }

    public void Dispose()
    {
        Stream.Dispose();
        _client.Dispose();
    }
}
