using JitRealm.Mud.Formatting;

namespace JitRealm.Mud.Network.Web;

/// <summary>
/// A player in a browser. Output is queued on the connection; there is no terminal, so no split
/// screen, no line editing and no full-screen editor.
/// </summary>
public sealed class WebSession : ISession, ISceneViewer
{
    private readonly WebConnection _connection;
    private IMudFormatter? _formatter;
    private bool _supportsAnsi = true;
    private bool _hideInput;

    public WebSession(WebConnection connection, string sessionId, WebLogin login, string? remoteAddress)
    {
        _connection = connection;
        SessionId = sessionId;
        Login = login;
        RemoteAddress = remoteAddress;
    }

    public string SessionId { get; }
    public WebLogin Login { get; }
    public string? RemoteAddress { get; }
    public string? PlayerId { get; set; }
    public string? PlayerName { get; set; }
    public bool IsWizard { get; set; }

    public bool SupportsAnsi
    {
        get => _supportsAnsi;
        set
        {
            _supportsAnsi = value;
            _formatter = null;
        }
    }

    public IMudFormatter Formatter => _formatter ??= _supportsAnsi ? new MudFormatter() : new PlainTextFormatter();
    public ITerminalUI? TerminalUI => null;
    public bool SupportsSplitScreen => false;
    public bool SupportsInteractiveEditor => false;

    public (int Width, int Height) TerminalSize
    {
        get => _connection.TerminalSize;
        set => _connection.TerminalSize = value;
    }

    public bool IsConnected => _connection.IsOpen;

    public Task WriteLineAsync(string text) => WriteAsync(text + "\n");

    public Task WriteAsync(string text)
    {
        _connection.Send(new OutputMessage(text.ReplaceLineEndings("\n")));
        return Task.CompletedTask;
    }

    public Task<string?> ReadLineAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_connection.TryReadLine(out var line) ? line : null);

    public Task<char?> ReadCharAsync(CancellationToken cancellationToken = default) => Task.FromResult<char?>(null);

    public bool HasPendingInput => _connection.HasPendingInput;

    public bool HideInput
    {
        get => _hideInput;
        set
        {
            if (_hideInput == value)
                return;
            _hideInput = value;
            _connection.Send(new InputModeMessage(value));
        }
    }

    /// <summary>What the client was last told about its surroundings, and when it may be told again.</summary>
    internal string? LastState { get; set; }
    internal int StateRevision { get; set; }
    internal long NextStateAt { get; set; }

    /// <summary>Rooms seen during this visit, name by blueprint, for the map.</summary>
    internal Dictionary<string, string> VisitedRooms { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Where the visible exits of those rooms lead, for the lines on the map.</summary>
    internal Dictionary<string, string[]> VisitedExits { get; } = new(StringComparer.OrdinalIgnoreCase);

    public void Send<T>(T message) => _connection.Send(message);

    public void Bubble(string actorId, string text) => Send(new BubbleMessage(actorId, text));

    public bool TryReadWalk(out WalkRequest? walk) => _connection.TryReadWalk(out walk);

    public bool TryReadAppearance(out AppearanceRequest? request) => _connection.TryReadAppearance(out request);

    /// <summary>The scene the client has, or null when it has none, and when it may be told again.</summary>
    internal SceneSnapshot? Scene { get; set; }
    internal long NextSceneAt { get; set; }

    /// <summary>When a step may next take a door.</summary>
    internal long NextDoorAt { get; set; }

    /// <summary>Close, telling the client why.</summary>
    public void Close(int code, string reason)
    {
        if (code != WebProtocol.CloseNormal)
            _connection.Send(new CloseMessage(code, reason));
        _connection.Close(code, reason);
    }

    public Task CloseAsync()
    {
        _connection.Close(WebProtocol.CloseNormal, "Goodbye");
        return Task.CompletedTask;
    }
}
