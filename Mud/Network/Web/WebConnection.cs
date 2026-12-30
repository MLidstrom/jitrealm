using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network.Web;

/// <summary>
/// One WebSocket: a loop that reads and checks what the client sends, and one that sends what the
/// game has for it. Both queues are bounded, so neither a flood nor a client that stops reading can
/// make the server grow, and the game loop never waits for a socket.
/// </summary>
public sealed class WebConnection
{
    public const int MaxQueuedInput = 20;
    public const int MaxQueuedOutput = 512;
    public const int MaxQueuedOutputBytes = 1024 * 1024;

    private const double CommandsPerSecond = 5;
    private const double CommandBurst = 10;
    private const int MaxFaults = 50;

    // Walking has its own limit, so that it does not use up that for commands
    private const double WalksPerSecond = 10;
    private const double WalkBurst = 10;
    private const int MaxQueuedWalks = 10;
    private const int MaxQueuedLooks = 4;

    private readonly WebSocket _socket;
    private readonly Channel<string> _input = Channel.CreateBounded<string>(MaxQueuedInput);
    private readonly Channel<WalkRequest> _walks = Channel.CreateBounded<WalkRequest>(MaxQueuedWalks);
    private readonly Channel<AppearanceRequest> _looks = Channel.CreateBounded<AppearanceRequest>(MaxQueuedLooks);
    private double _walkTokens = WalkBurst;
    private long _lastWalkRefill = Environment.TickCount64;
    private readonly Channel<byte[]> _output = Channel.CreateBounded<byte[]>(MaxQueuedOutput);
    private readonly CancellationTokenSource _abort = new();
    private readonly object _closeLock = new();
    private int _queuedBytes;
    private volatile bool _closing;
    private volatile bool _discardOutput;
    private int _closeCode = WebProtocol.CloseNormal;
    private string _closeReason = "";
    private double _tokens = CommandBurst;
    private long _lastRefill = Environment.TickCount64;
    private int _faults;

    public WebConnection(WebSocket socket) => _socket = socket;

    public bool IsOpen => !_closing;

    public (int Width, int Height) TerminalSize { get; set; } = (80, 24);

    public bool HasPendingInput => _input.Reader.TryPeek(out _);

    public bool TryReadLine(out string? line) => _input.Reader.TryRead(out line);

    public bool TryReadWalk(out WalkRequest? walk) => _walks.Reader.TryRead(out walk);

    public bool TryReadAppearance(out AppearanceRequest? request) => _looks.Reader.TryRead(out request);

    /// <summary>Queue a message. Returns at once; a client that has fallen too far behind is dropped.</summary>
    public void Send<T>(T message)
    {
        if (_closing)
            return;

        var bytes = WebProtocol.Encode(message);
        if (Interlocked.Add(ref _queuedBytes, bytes.Length) <= MaxQueuedOutputBytes && _output.Writer.TryWrite(bytes))
            return;

        Log.For("Web").LogWarning("Closing a slow client: its output queue is full");
        _discardOutput = true;
        Close(WebProtocol.CloseOverloaded, "Too far behind");
    }

    /// <summary>Close once what is queued has been sent. Safe to call more than once and from any thread.</summary>
    public void Close(int code, string reason)
    {
        lock (_closeLock)
        {
            if (_closing)
                return;
            _closeCode = code;
            _closeReason = reason;
            _closing = true;
        }

        _input.Writer.TryComplete();
        _output.Writer.TryComplete();
        // Whatever the client does, the connection is gone a few seconds from now
        _abort.CancelAfter(TimeSpan.FromSeconds(_discardOutput ? 1 : 3));
    }

    /// <summary>Serve the socket until it is closed.</summary>
    public async Task RunAsync()
    {
        var sending = SendLoopAsync();
        await ReceiveLoopAsync().ConfigureAwait(false);
        Close(WebProtocol.CloseNormal, "");
        await sending.ConfigureAwait(false);
    }

    private async Task SendLoopAsync()
    {
        try
        {
            await foreach (var bytes in _output.Reader.ReadAllAsync(_abort.Token).ConfigureAwait(false))
            {
                Interlocked.Add(ref _queuedBytes, -bytes.Length);
                if (!_discardOutput)
                    await _socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, _abort.Token).ConfigureAwait(false);
            }

            if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await _socket.CloseOutputAsync((WebSocketCloseStatus)_closeCode, _closeReason, _abort.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or IOException or ObjectDisposedException)
        {
            Close(WebProtocol.CloseNormal, "");
            _socket.Abort();
        }
    }

    private async Task ReceiveLoopAsync()
    {
        var buffer = new byte[WebProtocol.MaxClientMessageBytes + 1];
        try
        {
            while (true)
            {
                var length = 0;
                ValueWebSocketReceiveResult result;
                do
                {
                    result = await _socket.ReceiveAsync(buffer.AsMemory(length), _abort.Token).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                        return;
                    length += result.Count;

                    if (length > WebProtocol.MaxClientMessageBytes)
                    {
                        Close(WebProtocol.CloseTooBig, "Message too large");
                        await DrainAsync(buffer).ConfigureAwait(false);
                        return;
                    }
                }
                while (!result.EndOfMessage);

                // After our close, only the client's answer is of interest
                if (_closing)
                    continue;
                if (result.MessageType != WebSocketMessageType.Text)
                    Close(WebProtocol.CloseUnsupported, "Text messages only");
                else
                    Handle(buffer.AsMemory(0, length));
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or WebSocketException or IOException or ObjectDisposedException)
        {
            // The client is gone, or did not answer our close in time
        }
    }

    // Read on until the client answers our close, so that it gets the reason
    private async Task DrainAsync(byte[] buffer)
    {
        while ((await _socket.ReceiveAsync(buffer.AsMemory(), _abort.Token).ConfigureAwait(false)).MessageType != WebSocketMessageType.Close)
        {
        }
    }

    private void Handle(ReadOnlyMemory<byte> utf8)
    {
        try
        {
            using var document = JsonDocument.Parse(utf8);
            var message = document.RootElement;
            switch (Text(message, "type"))
            {
                case "input":
                    Input(Text(message, "text"));
                    return;
                case "resize" when Number(message, "width") is { } width && Number(message, "height") is { } height:
                    TerminalSize = (Math.Clamp(width, 40, 300), Math.Clamp(height, 10, 120));
                    return;
                case "walk" when Number(message, "x") is { } x && Number(message, "y") is { } y
                        && Text(message, "exit") is var exit && exit is not { Length: > 64 }:
                    Walk(new WalkRequest(x, y, exit, null));
                    return;
                case "sit" when Number(message, "x") is { } x && Number(message, "y") is { } y:
                    Walk(new WalkRequest(x, y, null, null, Sit: true));
                    return;
                case "step" when Text(message, "direction") is "north" or "south" or "east" or "west":
                    Walk(new WalkRequest(0, 0, null, Text(message, "direction")));
                    return;
                case "turn" when Text(message, "way") is "left" or "right":
                    Walk(new WalkRequest(0, 0, null, null, Turn: Text(message, "way")));
                    return;
                case "appearance" when Text(message, "look") is var look && look is not { Length: > LookCatalog.MaxLine }:
                    TakeCommand(_looks.Writer, new AppearanceRequest(look, message.TryGetProperty("skip", out var skip) && skip.ValueKind == JsonValueKind.True));
                    return;
                case "ping":
                    Send(new PongMessage(message.TryGetProperty("t", out var t) && t.ValueKind == JsonValueKind.Number ? t.Clone() : null));
                    return;
                case "hello":
                    return;
                default:
                    Fault("invalid_message", "Unknown message.");
                    return;
            }
        }
        // GetString throws InvalidOperationException on half a surrogate pair
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            Fault("invalid_message", "Not a JSON message.");
        }
    }

    private void Input(string? text)
    {
        if (text is null || text.Any(c => c is '\r' or '\n'))
        {
            Fault("invalid_message", "Input is one line of text.");
            return;
        }
        if (text.Length > WebProtocol.MaxInputLength)
        {
            Fault("too_large", "That line is too long.");
            return;
        }

        TakeCommand(_input.Writer, text);
    }

    // What a browser asks for in other ways than by typing counts as a command too
    private void TakeCommand<T>(ChannelWriter<T> queue, T request)
    {
        var now = Environment.TickCount64;
        _tokens = Math.Min(CommandBurst, _tokens + (now - _lastRefill) / 1000.0 * CommandsPerSecond);
        _lastRefill = now;

        if (_tokens < 1 || !queue.TryWrite(request))
        {
            Fault("rate_limited", "Too many commands. Slow down.");
            return;
        }

        _tokens -= 1;
        _faults = 0;
    }

    private void Walk(WalkRequest request)
    {
        var now = Environment.TickCount64;
        _walkTokens = Math.Min(WalkBurst, _walkTokens + (now - _lastWalkRefill) / 1000.0 * WalksPerSecond);
        _lastWalkRefill = now;

        if (_walkTokens < 1 || !_walks.Writer.TryWrite(request))
        {
            Fault("walk_rate_limited", "Too many steps. Slow down.");
            return;
        }

        _walkTokens -= 1;
        _faults = 0;
    }

    private void Fault(string code, string message)
    {
        if (++_faults > MaxFaults)
            Close(WebProtocol.ClosePolicy, "Too many bad messages");
        else
            Send(new ErrorMessage(code, message));
    }

    private static string? Text(JsonElement message, string name) =>
        message.ValueKind == JsonValueKind.Object && message.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int? Number(JsonElement message, string name) =>
        message.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)
            ? number
            : null;
}
