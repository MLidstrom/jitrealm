using System.Net.Sockets;
using System.Text;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Formatting;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network;

/// <summary>
/// Session implementation for telnet TCP connections.
/// </summary>
public sealed class TelnetSession : ISession, IDisposable
{
    // Telnet protocol bytes
    private const byte Iac = 255;
    private const byte Will = 251;
    private const byte Wont = 252;
    private const byte Do = 253;
    private const byte Dont = 254;
    private const byte Sb = 250;
    private const byte Se = 240;
    private const byte Naws = 31;  // Negotiate About Window Size
    private const byte Echo = 1;   // Echo option
    private const byte Sga = 3;    // Suppress Go Ahead

    private readonly ISessionTransport _transport;
    private readonly Stream _stream;
    private readonly object _sendLock = new();
    private Task _lastSend = Task.CompletedTask;
    private const int MaxPendingBytes = 1024 * 1024;
    private int _pendingBytes;
    private volatile bool _tooSlow;
    private readonly StringBuilder _currentLine = new();
    private readonly Queue<string> _completedLines = new();
    private readonly Queue<char> _pendingChars = new();
    private readonly byte[] _readBuffer = new byte[4096];
    private readonly byte[] _filteredBuffer = new byte[4096];
    private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();
    private readonly char[] _charBuffer = new char[4096];
    private bool _sawCarriageReturn;
    private const int MaxQueuedLines = 100;
    // Telnet parsing state:
    // 0=normal, 1=after IAC, 2=after IAC (WILL/WONT/DO/DONT) expecting option,
    // 3=subnegotiation data, 4=subnegotiation expecting option, 5=subnegotiation after IAC.
    private int _telnetState;
    private byte _telnetVerb;
    private byte _sbOption;
    private readonly byte[] _sbBuffer = new byte[64];
    private int _sbLen;
    private bool _disposed;
    private bool _supportsAnsi = true;
    private bool _characterMode;  // True when in character-at-a-time mode (for editors)
    private bool _lineEditMode;   // True when using line editor with history
    private readonly LineEditor _lineEditor = new();
    private IMudFormatter? _formatter;
    private ITerminalUI? _terminalUI;
    private bool _splitScreenEnabled;
    private (int Width, int Height) _terminalSize = (80, 24);

    public string SessionId { get; }
    public string? PlayerId { get; set; }
    public string? PlayerName { get; set; }
    public bool IsWizard { get; set; }
    public bool IsConnected => !_disposed && !_tooSlow && _transport.IsConnected;
    /// <summary>
    /// Address of the connected client, or null when unknown.
    /// </summary>
    public string? RemoteAddress => _transport.RemoteAddress;

    public bool HideInput
    {
        get => _lineEditor.HideInput;
        set
        {
            _lineEditor.HideInput = value;

            // Before login the client echoes what is typed. WILL ECHO makes it stop, WONT gives it back.
            if (!_characterMode)
                SendTelnetCommand(value ? Will : Wont, Echo);
        }
    }

    /// <summary>
    /// True once the server echoes input itself (after login), false while the client does.
    /// </summary>
    public bool EchoesInput => _characterMode;

    public bool HasPendingInput => _completedLines.Count > 0 || (_transport.IsConnected && _transport.Available > 0);

    public bool SupportsAnsi
    {
        get => _supportsAnsi;
        set
        {
            _supportsAnsi = value;
            _formatter = null; // Force re-creation
        }
    }

    public IMudFormatter Formatter =>
        _formatter ??= _supportsAnsi ? new MudFormatter() : new PlainTextFormatter();

    public ITerminalUI? TerminalUI => _terminalUI;

    public bool SupportsSplitScreen => _splitScreenEnabled && _supportsAnsi;

    /// <summary>
    /// Whether line edit mode (with command history) is currently enabled.
    /// </summary>
    public bool IsLineEditModeEnabled => _lineEditMode;

    public (int Width, int Height) TerminalSize
    {
        get => _terminalSize;
        set => _terminalSize = ClampSize(value.Width, value.Height);
    }

    // The client says how big its terminal is, and lines are padded out to that width
    private static (int Width, int Height) ClampSize(int width, int height) =>
        (Math.Clamp(width, 40, 500), Math.Clamp(height, 10, 300));

    public TelnetSession(TcpClient client, string sessionId)
        : this(new TcpTransport(client), sessionId)
    {
    }

    public TelnetSession(ISessionTransport transport, string sessionId)
    {
        _transport = transport;
        SessionId = sessionId;

        _stream = transport.Stream;
        transport.WindowSizeChanged += ApplyTerminalSize;
        // Request NAWS so we can react to terminal resizes.
        // Many clients will respond WILL NAWS + SB NAWS <w><h>.
        SendTelnetCommand(Do, Naws);
    }

    /// <summary>
    /// Enable split-screen terminal UI with fixed status bar and input line.
    /// </summary>
    public async Task EnableSplitScreenAsync()
    {
        if (!_supportsAnsi) return;

        _splitScreenEnabled = true;
        _terminalUI = new SplitScreenUI(
            WriteRawAsync,
            Formatter,
            _terminalSize.Width,
            _terminalSize.Height
        );

        await _terminalUI.InitializeAsync();
    }

    /// <summary>
    /// Disable split-screen UI and return to simple scrolling mode.
    /// </summary>
    public async Task DisableSplitScreenAsync()
    {
        if (_terminalUI != null)
        {
            await _terminalUI.ResetTerminalAsync();
        }

        _splitScreenEnabled = false;
        _terminalUI = null;
    }

    /// <summary>
    /// Enable character-at-a-time mode for interactive editors.
    /// This negotiates telnet options to disable local echo and line buffering.
    /// </summary>
    public void EnableCharacterMode()
    {
        if (_characterMode) return;
        _characterMode = true;

        // WILL ECHO: Server will echo, client should not
        SendTelnetCommand(Will, Echo);
        // WILL SGA: Suppress go-ahead (full duplex mode)
        SendTelnetCommand(Will, Sga);
        // DO SGA: Ask client to also suppress go-ahead
        SendTelnetCommand(Do, Sga);
    }

    /// <summary>
    /// Disable character-at-a-time mode and return to line mode.
    /// </summary>
    public void DisableCharacterMode()
    {
        if (!_characterMode) return;
        _characterMode = false;

        // WONT ECHO: Server won't echo, client can echo locally
        SendTelnetCommand(Wont, Echo);
        // Note: We keep SGA enabled as it doesn't hurt normal operation
    }

    /// <summary>
    /// Enable line edit mode with command history.
    /// This enables character mode and uses the LineEditor for input processing.
    /// </summary>
    public void EnableLineEditMode()
    {
        if (_lineEditMode) return;
        _lineEditMode = true;
        EnableCharacterMode();
    }

    /// <summary>
    /// Disable line edit mode and return to client-side line editing.
    /// </summary>
    public void DisableLineEditMode()
    {
        if (!_lineEditMode) return;
        _lineEditMode = false;
        _lineEditor.Reset();
        DisableCharacterMode();
    }

    /// <summary>
    /// Everything sent goes through here, one write at a time and in the order asked for. Game output
    /// is not awaited, and a stream does not allow a new write while another is pending.
    /// </summary>
    private Task SendAsync(byte[] bytes)
    {
        lock (_sendLock)
        {
            if (_tooSlow)
                return Task.CompletedTask;

            // A client that has stopped reading would otherwise make the queue grow without end
            if (Volatile.Read(ref _pendingBytes) > MaxPendingBytes)
            {
                _tooSlow = true;
                Log.For("Server").LogWarning("[{SessionId}] Disconnected: the client does not read what is sent to it", SessionId);
                _transport.Dispose(); // ends the write that is waiting
                return Task.CompletedTask;
            }

            Interlocked.Add(ref _pendingBytes, bytes.Length);
            return _lastSend = SendAfterAsync(_lastSend, bytes);
        }
    }

    // UTF-8 so Unicode box drawing (used by Spectre.Console tables/panels) renders correctly.
    private Task SendAsync(string text) => SendAsync(Encoding.UTF8.GetBytes(text));

    private async Task SendAfterAsync(Task previous, byte[] bytes)
    {
        // A failure belongs to whoever asked for that write, not to the next one.
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        try
        {
            await _stream.WriteAsync(bytes);
            await _stream.FlushAsync();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            // Connection lost
        }
        catch (Exception ex)
        {
            Log.For("Server").LogWarning(ex, "[{SessionId}] Sending failed", SessionId);
        }
        finally
        {
            Interlocked.Add(ref _pendingBytes, -bytes.Length);
        }
    }

    /// <summary>
    /// Write raw text directly to the stream, bypassing terminal UI routing.
    /// Used by the terminal UI itself and for ANSI sequences.
    /// </summary>
    public Task WriteRawAsync(string text) => IsConnected ? SendAsync(text) : Task.CompletedTask;

    public Task WriteLineAsync(string text)
    {
        if (!IsConnected) return Task.CompletedTask;

        // Route through split-screen UI (handles scroll region); otherwise telnet line endings.
        return _terminalUI?.SupportsSplitScreen == true
            ? _terminalUI.WriteOutputAsync(text)
            : SendAsync(text + "\r\n");
    }

    public Task WriteAsync(string text) => WriteRawAsync(text);

    /// <summary>
    /// Non-blocking read - returns null if no complete line available.
    /// Used by the game loop for polling input.
    /// </summary>
    public Task<string?> ReadLineAsync(CancellationToken cancellationToken = default)
    {
        if (!IsConnected) return Task.FromResult<string?>(null);

        try
        {
            PumpAvailableBytes();

            if (_completedLines.Count > 0)
                return Task.FromResult<string?>(_completedLines.Dequeue());

            return Task.FromResult<string?>(null);
        }
        catch (IOException)
        {
            // Connection lost
            return Task.FromResult<string?>(null);
        }
    }

    /// <summary>
    /// Blocking read - waits for a complete line of input.
    /// Used by login/registration flow.
    /// </summary>
    public async Task<string?> ReadLineBlockingAsync(CancellationToken cancellationToken = default)
    {
        while (IsConnected && !cancellationToken.IsCancellationRequested)
        {
            var line = await ReadLineAsync(cancellationToken);
            if (line is not null)
                return line;

            // Light backoff: avoids spinning while still feeling responsive for login prompts.
            await Task.Delay(10, cancellationToken);
        }

        return null;
    }

    /// <summary>
    /// Non-blocking read of a single character.
    /// Used by interactive editors for character-by-character input.
    /// </summary>
    public Task<char?> ReadCharAsync(CancellationToken cancellationToken = default)
    {
        if (!IsConnected) return Task.FromResult<char?>(null);

        try
        {
            PumpAvailableChars();

            if (_pendingChars.Count > 0)
                return Task.FromResult<char?>(_pendingChars.Dequeue());

            return Task.FromResult<char?>(null);
        }
        catch (IOException)
        {
            return Task.FromResult<char?>(null);
        }
    }

    public async Task CloseAsync()
    {
        if (_disposed) return;

        try
        {
            // Reset terminal to normal mode if split-screen was active
            if (_terminalUI != null)
            {
                await _terminalUI.ResetTerminalAsync();
            }

            // Not for ever: a client that has stopped reading must not hold up the game.
            await WriteRawAsync("Goodbye!\r\n").WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch
        {
            // Ignore errors during close
        }

        Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _stream.Dispose();
        _transport.Dispose();
    }

    /// <summary>
    /// Read one chunk of what is available, strip telnet negotiation (when the transport speaks
    /// telnet) and decode the text into <see cref="_charBuffer"/>.
    /// Returns the number of characters decoded (0 when the chunk held only negotiation), or -1
    /// when the stream has ended.
    /// </summary>
    private int ReadChunk()
    {
        // IMPORTANT:
        // Do NOT use NetworkStream.DataAvailable together with StreamReader buffering.
        // We read raw bytes based on the transport's Available count to avoid the "one command behind" bug.
        var toRead = Math.Min(_transport.Available, _readBuffer.Length);
        var bytesRead = _stream.Read(_readBuffer, 0, toRead);
        if (bytesRead <= 0)
            return -1;

        var filteredLen = 0;
        for (var i = 0; i < bytesRead; i++)
        {
            var b = _readBuffer[i];

            if (!_transport.SpeaksTelnet)
            {
                _filteredBuffer[filteredLen++] = b;
                continue;
            }

            switch (_telnetState)
            {
                case 0: // normal
                    if (b == Iac) // IAC
                    {
                        _telnetState = 1;
                        continue;
                    }
                    _filteredBuffer[filteredLen++] = b;
                    break;

                case 1: // after IAC
                    // Escaped 255 (IAC IAC) => literal 255 in stream
                    if (b == Iac)
                    {
                        _telnetState = 0;
                        _filteredBuffer[filteredLen++] = 255;
                        break;
                    }

                    // Subnegotiation start: IAC SB
                    if (b == Sb)
                    {
                        _telnetState = 4; // expecting subnegotiation option
                        _sbLen = 0;
                        break;
                    }

                    // Negotiation verbs that take an option byte next: WILL/WONT/DO/DONT
                    if (b is Will or Wont or Do or Dont)
                    {
                        _telnetVerb = b;
                        _telnetState = 2;
                        break;
                    }

                    // Anything else: ignore and return to normal
                    _telnetState = 0;
                    break;

                case 2: // expecting option byte after WILL/WONT/DO/DONT
                    HandleTelnetNegotiation(_telnetVerb, b);
                    _telnetState = 0;
                    break;

                case 4: // subnegotiation: expecting option byte
                    _sbOption = b;
                    _telnetState = 3;
                    break;

                case 3: // subnegotiation: read until IAC SE
                    if (b == Iac)
                    {
                        _telnetState = 5;
                        break;
                    }
                    if (_sbLen < _sbBuffer.Length)
                        _sbBuffer[_sbLen++] = b;
                    break;

                case 5: // subnegotiation: after IAC
                    if (b == Se)
                    {
                        HandleSubnegotiation(_sbOption, _sbBuffer, _sbLen);
                        _telnetState = 0;
                        break;
                    }
                    if (b == Iac)
                    {
                        // Escaped IAC within SB
                        if (_sbLen < _sbBuffer.Length)
                            _sbBuffer[_sbLen++] = Iac;
                        _telnetState = 3;
                        break;
                    }
                    // Unknown command within SB, continue consuming data.
                    _telnetState = 3;
                    break;
            }
        }

        if (filteredLen == 0)
            return 0;

        return _decoder.GetChars(_filteredBuffer, 0, filteredLen, _charBuffer, 0, flush: false);
    }

    private void PumpAvailableBytes()
    {
        // One chunk per call, and none while lines are waiting: a client that sends faster
        // than the game answers is held back by the connection instead of filling memory,
        // and cannot keep the game loop here.
        if (IsConnected && _completedLines.Count < MaxQueuedLines && _transport.Available > 0)
        {
            var charCount = ReadChunk();
            if (charCount < 0)
                return;

            for (var c = 0; c < charCount; c++)
            {
                var ch = _charBuffer[c];

                // Line edit mode: route all characters through the LineEditor
                if (_lineEditMode)
                {
                    ProcessLineEditChar(ch);
                    continue;
                }

                // Normal mode: simple line accumulation

                // Handle CRLF, LF, or CR.
                if (ch == '\r')
                {
                    _sawCarriageReturn = true;
                    CompleteLine();
                    continue;
                }

                if (ch == '\n')
                {
                    if (_sawCarriageReturn)
                    {
                        _sawCarriageReturn = false;
                        continue; // swallow LF after CR
                    }
                    CompleteLine();
                    continue;
                }

                // Some telnet clients send CR NUL; ignore NUL right after CR.
                if (_sawCarriageReturn && ch == '\0')
                {
                    _sawCarriageReturn = false;
                    continue;
                }
                _sawCarriageReturn = false;

                // Backspace handling (BS or DEL)
                if (ch == '\b' || ch == (char)127)
                {
                    if (_currentLine.Length > 0)
                        _currentLine.Length -= 1;
                    continue;
                }

                if (_currentLine.Length < LineEditor.MaxLineLength && (ch is '\t' or '\r' or '\n' || !char.IsControl(ch)))
                    _currentLine.Append(ch);
            }
        }
    }

    /// <summary>
    /// Process a character through the line editor (when in line edit mode).
    /// </summary>
    private void ProcessLineEditChar(char ch)
    {
        // Handle CR/LF: convert to single newline for the editor
        if (ch == '\r')
        {
            _sawCarriageReturn = true;
            var result = _lineEditor.ProcessChar('\n');
            HandleLineEditResult(result);
            return;
        }

        if (ch == '\n')
        {
            if (_sawCarriageReturn)
            {
                _sawCarriageReturn = false;
                return; // swallow LF after CR
            }
            var result = _lineEditor.ProcessChar('\n');
            HandleLineEditResult(result);
            return;
        }

        // CR NUL handling
        if (_sawCarriageReturn && ch == '\0')
        {
            _sawCarriageReturn = false;
            return;
        }
        _sawCarriageReturn = false;

        // Process all other characters through the editor
        var editResult = _lineEditor.ProcessChar(ch);
        HandleLineEditResult(editResult);
    }

    private void HandleLineEditResult(LineEditResult result)
    {
        // Echo feedback to the terminal
        if (!string.IsNullOrEmpty(result.Echo))
            _ = SendAsync(result.Echo);

        // If a line was completed, queue it
        if (result.CompletedLine is not null)
        {
            _completedLines.Enqueue(result.CompletedLine);
        }
    }

    private void CompleteLine()
    {
        var line = _currentLine.ToString();
        _currentLine.Clear();
        _completedLines.Enqueue(line);
    }

    /// <summary>
    /// Pump available bytes into the character queue (for ReadCharAsync).
    /// Similar to PumpAvailableBytes but does not build lines.
    /// </summary>
    private void PumpAvailableChars()
    {
        while (IsConnected && _transport.Available > 0)
        {
            var charCount = ReadChunk();
            if (charCount < 0)
                return;

            for (var c = 0; c < charCount; c++)
            {
                _pendingChars.Enqueue(_charBuffer[c]);
            }
        }
    }

    private void SendTelnetCommand(byte verb, byte option)
    {
        if (!_transport.SpeaksTelnet || !IsConnected) return;

        _ = SendAsync([Iac, verb, option]);
    }

    private void HandleTelnetNegotiation(byte verb, byte option)
    {
        // We only care about NAWS right now.
        if (verb == Will && option == Naws)
        {
            // Client says it WILL send window size -> acknowledge.
            SendTelnetCommand(Do, Naws);
        }
        else if (verb == Wont && option == Naws)
        {
            // Client refuses. Keep default size.
        }
        else if (verb == Do && option == Naws)
        {
            // Client asks us to perform NAWS (not applicable for server); refuse.
            SendTelnetCommand(Wont, Naws);
        }
    }

    private void HandleSubnegotiation(byte option, byte[] buffer, int len)
    {
        if (option != Naws)
            return;

        if (len < 4)
            return;

        ApplyTerminalSize((buffer[0] << 8) | buffer[1], (buffer[2] << 8) | buffer[3]);
    }

    private void ApplyTerminalSize(int width, int height)
    {
        // Some clients can send zeros during startup; ignore those.
        if (width <= 0 || height <= 0)
            return;

        (width, height) = ClampSize(width, height);

        if (_terminalSize.Width == width && _terminalSize.Height == height)
            return;

        _terminalSize = (width, height);

        // If split-screen is active, resize the UI immediately so the status bar fills the new width.
        if (_terminalUI is SplitScreenUI ui && _splitScreenEnabled && _supportsAnsi)
        {
            _ = ui.ResizeAsync(width, height);
        }
    }
}
