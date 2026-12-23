using System.Net;
using System.Net.Sockets;
using System.Text;
using JitRealm.Mud.Network;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Pins how a telnet session reads and writes over a real loopback connection, so the transport
/// underneath it can change without changing what players see.
/// </summary>
public sealed class TelnetSessionTests : IDisposable
{
    private const byte Iac = 255, Will = 251, Do = 253, Sb = 250, Se = 240, Naws = 31, Echo = 1, Sga = 3;

    private readonly TcpClient _remote;
    private readonly TelnetSession _session;

    public TelnetSessionTests()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _remote = new TcpClient();
        _remote.Connect(IPAddress.Loopback, port);
        var accepted = listener.AcceptTcpClient();
        listener.Stop();
        _session = new TelnetSession(accepted, "telnet-test");
    }

    public void Dispose()
    {
        _session.Dispose();
        _remote.Dispose();
    }

    [Fact]
    public async Task AHugeTerminalSizeIsCapped()
    {
        Send(Iac, Sb, Naws, 0xFE, 0xFE, 0xFE, 0xFE, Iac, Se);
        Send("x\r\n");
        Assert.Equal("x", await NextLineAsync());

        Assert.Equal((500, 300), _session.TerminalSize);

        _session.TerminalSize = (int.MaxValue, 0);
        Assert.Equal((500, 10), _session.TerminalSize);
    }

    private void Send(params byte[] bytes) => _remote.GetStream().Write(bytes);

    private void Send(string text) => Send(Encoding.UTF8.GetBytes(text));

    private async Task<string?> NextLineAsync()
    {
        var end = DateTime.UtcNow.AddSeconds(3);
        while (DateTime.UtcNow < end)
        {
            var line = await _session.ReadLineAsync();
            if (line is not null)
                return line;
            await Task.Delay(5);
        }
        return null;
    }

    private async Task<string> NextCharsAsync(int count)
    {
        var text = new StringBuilder();
        var end = DateTime.UtcNow.AddSeconds(3);
        while (text.Length < count && DateTime.UtcNow < end)
        {
            var ch = await _session.ReadCharAsync();
            if (ch is { } c)
                text.Append(c);
            else
                await Task.Delay(5);
        }
        return text.ToString();
    }

    /// <summary>Bytes the server has sent to the remote side so far.</summary>
    private byte[] ReceivedByRemote(int atLeast)
    {
        var received = new List<byte>();
        var buffer = new byte[256];
        var stream = _remote.GetStream();
        var end = DateTime.UtcNow.AddSeconds(3);
        while (received.Count < atLeast && DateTime.UtcNow < end)
        {
            if (_remote.Available > 0)
                received.AddRange(buffer.AsSpan(0, stream.Read(buffer, 0, buffer.Length)).ToArray());
            else
                Thread.Sleep(5);
        }
        return received.ToArray();
    }

    [Fact]
    public void NewSession_AsksTheClientForItsWindowSize()
    {
        Assert.Equal(new[] { Iac, Do, Naws }, ReceivedByRemote(3).Take(3));
    }

    [Fact]
    public async Task ReadsLinesEndedByCrLf_Cr_Or_Lf()
    {
        Send("look\r\nnorth\rsouth\n");

        Assert.Equal("look", await NextLineAsync());
        Assert.Equal("north", await NextLineAsync());
        Assert.Equal("south", await NextLineAsync());
    }

    [Fact]
    public async Task CrFollowedByNul_IsOneLineBreak()
    {
        Send("a\r\0b\r\n");

        Assert.Equal("a", await NextLineAsync());
        Assert.Equal("b", await NextLineAsync());
    }

    [Fact]
    public async Task BackspaceEditsTheLine()
    {
        Send("looq\b" + "k\r\n");

        Assert.Equal("look", await NextLineAsync());
    }

    [Fact]
    public async Task TelnetNegotiationIsNotPartOfTheText()
    {
        Send(Iac, Will, Echo);
        Send("hi\r\n");

        Assert.Equal("hi", await NextLineAsync());
    }

    [Fact]
    public async Task ReportsTheWindowSizeFromNaws()
    {
        Send(Iac, Sb, Naws, 0, 120, 0, 40, Iac, Se);
        Send("x\r\n");

        await NextLineAsync();

        Assert.Equal((120, 40), _session.TerminalSize);
    }

    [Fact]
    public async Task KeepsUtf8CharactersSplitAcrossPackets()
    {
        var bytes = Encoding.UTF8.GetBytes("é\r\n");
        Send(bytes[0]);
        await Task.Delay(50);
        Send(bytes[1], bytes[2], bytes[3]);

        Assert.Equal("é", await NextLineAsync());
    }

    [Fact]
    public async Task ReadsSingleCharactersForEditors()
    {
        Send("ab");

        Assert.Equal("ab", await NextCharsAsync(2));
    }

    [Fact]
    public async Task WritesLinesWithCrLf()
    {
        await _session.WriteLineAsync("Hello");

        var received = Encoding.UTF8.GetString(ReceivedByRemote(10).Skip(3).ToArray());
        Assert.Equal("Hello\r\n", received);
    }

    [Fact]
    public async Task LineEditMode_TakesOverTheEcho()
    {
        _session.EnableLineEditMode();
        Send("ab");
        await Task.Delay(50);
        Send("\r\n");

        Assert.Equal("ab", await NextLineAsync());
        var text = Encoding.ASCII.GetString(ReceivedByRemote(3 + 9 + 2));
        Assert.Contains("ab", text);
        Assert.True(_session.EchoesInput);
        Assert.True(_session.IsLineEditModeEnabled);
    }

    [Fact]
    public async Task HiddenInput_IsNotEchoed()
    {
        _session.EnableLineEditMode();
        _session.HideInput = true;
        Send("secret\r\n");

        Assert.Equal("secret", await NextLineAsync());
        var text = Encoding.ASCII.GetString(ReceivedByRemote(1));
        Assert.DoesNotContain("secret", text);
    }

    [Fact]
    public async Task HideInput_BeforeLineEditMode_AsksTheClientToStopEchoing()
    {
        _ = ReceivedByRemote(3);
        _session.HideInput = true;

        Assert.Equal(new[] { Iac, Will, Echo }, ReceivedByRemote(3).Take(3));
        await Task.CompletedTask;
    }

    [Fact]
    public async Task CloseAsync_DisconnectsTheSession()
    {
        await _session.CloseAsync();

        Assert.False(_session.IsConnected);
    }

    [Fact]
    public void FirstBytesSentAreNotAByteOrderMark()
    {
        Assert.NotEqual(new byte[] { 0xEF, 0xBB, 0xBF }, ReceivedByRemote(3).Take(3));
    }

    [Fact]
    public async Task TransportWithoutTelnet_SendsNoNegotiationAndReadsPlainText()
    {
        var transport = new PlainTransport();
        using var session = new TelnetSession(transport, "ssh-test");

        session.EnableLineEditMode();
        session.HideInput = true;
        transport.Receive("pass\r\n");
        var line = await session.ReadLineAsync();
        await session.WriteLineAsync("Hi");

        Assert.Equal("pass", line);
        // Only the line break that ends the hidden input, then the text: no negotiation bytes.
        Assert.Equal("\r\nHi\r\n", transport.Sent());
    }

    [Fact]
    public void AClientThatStopsReadingIsDisconnected()
    {
        var transport = new PlainTransport { Hold = new TaskCompletionSource() };
        using var session = new TelnetSession(transport, "stuck-test");
        var line = new string('x', 100_000);

        for (var i = 0; i < 20 && session.IsConnected; i++)
            _ = session.WriteLineAsync(line);

        Assert.False(session.IsConnected);
        transport.Hold.SetResult();
    }

    /// <summary>Game output is not awaited, so it overlaps other output and the echo of what is typed.</summary>
    [Fact]
    public async Task OutputAndEchoDuringASlowWriteAreAllSentInOrder()
    {
        var transport = new PlainTransport { Hold = new TaskCompletionSource() };
        using var session = new TelnetSession(transport, "slow-test");
        session.EnableLineEditMode();

        var first = session.WriteLineAsync("one");
        var second = session.WriteLineAsync("two");
        transport.Receive("x");
        await session.ReadLineAsync();
        transport.Hold.SetResult();
        await Task.WhenAll(first, second);
        await session.WriteAsync("end");

        Assert.Equal("one\r\ntwo\r\nxend", transport.Sent());
    }
}

/// <summary>An in-memory transport that carries text only, like an SSH channel.</summary>
internal sealed class PlainTransport : ISessionTransport
{
    private readonly Queue<byte> _incoming = new();
    private readonly MemoryStream _outgoing = new();

    public PlainTransport() => Stream = new Pipe(this);

    public bool IsConnected => true;
    public int Available => _incoming.Count;
    public Stream Stream { get; }
    public string? RemoteAddress => null;
    public event Action<int, int>? WindowSizeChanged { add { } remove { } }
    public bool SpeaksTelnet => false;

    /// <summary>While set and not completed, writes wait: a client that reads slowly.</summary>
    public TaskCompletionSource? Hold { get; init; }

    public void Receive(string text)
    {
        foreach (var b in Encoding.UTF8.GetBytes(text))
            _incoming.Enqueue(b);
    }

    public string Sent() => Encoding.UTF8.GetString(_outgoing.ToArray());

    public void Dispose()
    {
    }

    private sealed class Pipe(PlainTransport owner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = Math.Min(count, owner._incoming.Count);
            for (var i = 0; i < n; i++)
                buffer[offset + i] = owner._incoming.Dequeue();
            return n;
        }

        public override void Write(byte[] buffer, int offset, int count) => owner._outgoing.Write(buffer, offset, count);

        public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (owner.Hold is { } hold)
                await hold.Task;
            Write(buffer, offset, count);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
