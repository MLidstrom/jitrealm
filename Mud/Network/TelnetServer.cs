using System.Net;
using System.Net.Sockets;

namespace JitRealm.Mud.Network;

/// <summary>
/// TCP server that accepts telnet connections.
/// </summary>
public sealed class TelnetServer : IDisposable
{
    private readonly TcpListener _listener;
    private readonly int _port;
    private int _sessionCounter;
    private bool _running;
    private bool _disposed;

    public event Action<TelnetSession>? OnClientConnected;

    public TelnetServer(int port, IPAddress? address = null)
    {
        _port = port;
        Address = address ?? IPAddress.Loopback;
        _listener = new TcpListener(Address, port);
    }

    /// <summary>The port listened on; with port 0 the system picks one when the server starts.</summary>
    public int Port => _running ? ((IPEndPoint)_listener.LocalEndpoint).Port : _port;

    public IPAddress Address { get; }

    /// <summary>
    /// Turn a configured address into one to listen on: an IP address, "localhost", or
    /// "any" for all interfaces. Anything else reports a warning and falls back to this machine only.
    /// </summary>
    public static IPAddress ParseBindAddress(string? text, Action<string> warn)
    {
        var value = text?.Trim() ?? "";
        if (value.Equals("any", StringComparison.OrdinalIgnoreCase) || value == "*")
            return IPAddress.Any;
        if (value.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            return IPAddress.Loopback;
        if (IPAddress.TryParse(value, out var address))
            return address;

        warn($"Warning: '{text}' is not a valid bind address. Listening on 127.0.0.1 only.");
        return IPAddress.Loopback;
    }

    /// <summary>
    /// Warning to show when the server can be reached from other machines, or null when it listens
    /// on this machine only. Telnet is not encrypted, so passwords cross the network in clear text.
    /// </summary>
    public static string? PlaintextWarning(IPAddress address) =>
        IPAddress.IsLoopback(address)
            ? null
            : "Warning: reachable from other machines. Telnet is not encrypted, so passwords " +
              "are sent in clear text. Put TLS in front of it (see SECURITY.md) before real players connect.";

    public void Start()
    {
        if (_running) return;

        _listener.Start();
        _running = true;
    }

    public void Stop()
    {
        if (!_running) return;

        _running = false;
        _listener.Stop();
    }

    /// <summary>
    /// Check for and accept any pending connections.
    /// Call this periodically from the game loop.
    /// </summary>
    public async Task AcceptPendingConnectionsAsync()
    {
        if (!_running) return;

        while (_listener.Pending())
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync();
                var sessionId = $"telnet-{Interlocked.Increment(ref _sessionCounter):D6}";
                var session = new TelnetSession(new TcpTransport(client), sessionId);

                OnClientConnected?.Invoke(session);
            }
            catch (SocketException)
            {
                // Listener was stopped
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Stop();
    }
}
