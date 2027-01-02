using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The player's end of a telnet or SSH connection. Waits for text rather than for time, so a slow
/// machine only makes the test slower.
/// </summary>
internal sealed class TestPlayer : IDisposable
{
    private static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(60);
    private static readonly Regex Ansi = new("\x1B\\[[0-9;?]*[A-Za-z]");

    private readonly Stream _stream;
    private readonly string _enter;
    private readonly TcpClient? _tcp;
    private readonly StringBuilder _received = new();
    private int _read;

    private TestPlayer(Stream stream, string enter, TcpClient? tcp)
    {
        _stream = stream;
        _enter = enter;
        _tcp = tcp;
    }

    public static async Task<TestPlayer> TelnetAsync(int port)
    {
        var client = new TcpClient();
        await client.ConnectAsync("127.0.0.1", port);
        return new TestPlayer(client.GetStream(), "\r\n", client);
    }

    /// <summary>
    /// A shell opened over SSH. Nothing is closed from this end: the server ends it, and SSH.NET
    /// deadlocks if both close at once.
    /// </summary>
    public static TestPlayer Ssh(Stream shell) => new(shell, "\r", null);

    public const string Password = "secret-pw";

    /// <summary>Accounts to log in to with <see cref="LogInAsync"/>.</summary>
    public static async Task CreateAccountsAsync(DriverSettings settings, params string[] names)
    {
        foreach (var name in names)
            await new PlayerAccountService(settings).CreateAccountAsync(name, Password, $"{name}@example.com".ToLowerInvariant());
    }

    public async Task LogInAsync(string name)
    {
        await SendAfterAsync("Email address:", $"{name}@example.com");
        await SendAfterAsync("Password:", Password);
    }

    /// <summary>A port nobody listens on at the moment.</summary>
    public static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    /// <summary>Wait until something accepts connections on the port; a server started on another thread is not listening at once.</summary>
    public static async Task WaitForPortAsync(int port, int timeoutSeconds = 30)
    {
        var until = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        while (true)
        {
            try
            {
                using var probe = new TcpClient();
                await probe.ConnectAsync(IPAddress.Loopback, port);
                return;
            }
            catch (SocketException) when (DateTime.UtcNow < until)
            {
                await Task.Delay(50);
            }
        }
    }

    /// <summary>Wait until the text appears after what has been seen before, then type a line.</summary>
    public async Task SendAfterAsync(string text, string line)
    {
        await ExpectAsync(text);
        await _stream.WriteAsync(Encoding.UTF8.GetBytes(line + _enter));
        await _stream.FlushAsync();
    }

    /// <summary>Type a line at once.</summary>
    public async Task SendAsync(string line)
    {
        await _stream.WriteAsync(Encoding.UTF8.GetBytes(line + _enter));
        await _stream.FlushAsync();
    }

    public async Task ExpectAsync(string text)
    {
        int at;
        while ((at = Ansi.Replace(_received.ToString(), "").IndexOf(text, _read, StringComparison.Ordinal)) < 0)
        {
            if (!await ReceiveAsync())
                Assert.Fail($"Disconnected while waiting for '{text}'. Received:\n{_received}");
        }

        _read = at + text.Length;
    }

    /// <summary>The text from what has been seen before up to the next occurrence.</summary>
    public async Task<string> ReadUntilAsync(string text)
    {
        var from = _read;
        await ExpectAsync(text);
        return Ansi.Replace(_received.ToString(), "")[from.._read];
    }

    /// <summary>End our half of a telnet connection, but keep listening.</summary>
    public void StopSending() => _tcp!.Client.Shutdown(SocketShutdown.Send);

    public async Task WaitForCloseAsync()
    {
        while (await ReceiveAsync()) { }
    }

    private async Task<bool> ReceiveAsync()
    {
        var buffer = new byte[4096];
        try
        {
            var count = await _stream.ReadAsync(buffer).AsTask().WaitAsync(GiveUp);
            _received.Append(Encoding.UTF8.GetString(buffer, 0, count));
            return count > 0;
        }
        catch (TimeoutException)
        {
            throw new TimeoutException($"Nothing more from the server. Received:\n{_received}");
        }
        catch (IOException)
        {
            return false;
        }
    }

    public void Dispose() => _tcp?.Dispose();
}
