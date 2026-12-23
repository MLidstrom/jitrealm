using SshChannel = FxSsh.Services.Channel;

namespace JitRealm.Mud.Network.Ssh;

/// <summary>
/// One SSH session channel as a byte pipe for a text session. Input from the client is buffered
/// for the game loop to poll; output is queued and sent by a background task, so a slow client can
/// never block the game loop.
/// </summary>
public sealed class SshTransport : ISessionTransport
{
    private const int MaxBufferedInputBytes = 64 * 1024;
    private const int MaxQueuedOutputChunks = 512;

    private readonly SshChannel _channel;
    private readonly object _inputLock = new();
    private readonly Queue<byte> _input = new();
    private readonly System.Threading.Channels.Channel<byte[]> _output =
        System.Threading.Channels.Channel.CreateBounded<byte[]>(new System.Threading.Channels.BoundedChannelOptions(MaxQueuedOutputChunks)
        {
            SingleReader = true,
            FullMode = System.Threading.Channels.BoundedChannelFullMode.Wait
        });
    private readonly Task _outputPump;
    private volatile bool _closed;
    private int _disposed;

    public SshTransport(SshChannel channel, string? remoteAddress, (int Width, int Height) windowSize)
    {
        _channel = channel;
        RemoteAddress = remoteAddress;
        WindowSize = windowSize;
        Stream = new PipeStream(this);

        channel.DataReceived += (_, data) => OnInput(data.Span);
        channel.WindowChange += (_, e) => OnWindowChange((int)e.WidthColumns, (int)e.HeightRows);
        channel.CloseReceived += (_, _) => MarkClosed();
        channel.ForceClosed += (_, _) => MarkClosed();

        _outputPump = Task.Run(PumpOutputAsync);
    }

    public bool IsConnected => !_closed;

    public int Available
    {
        get
        {
            lock (_inputLock)
                return _input.Count;
        }
    }

    public Stream Stream { get; }

    public string? RemoteAddress { get; }

    public bool SpeaksTelnet => false;

    /// <summary>
    /// Terminal size the client reported when it asked for a terminal, and later changes of it.
    /// </summary>
    public (int Width, int Height) WindowSize { get; private set; }

    public event Action<int, int>? WindowSizeChanged;

    /// <summary>Raised once, when the game is done with the channel and it has been closed.</summary>
    public event Action? Closed;

    private void OnInput(ReadOnlySpan<byte> data)
    {
        // The span is only valid inside this call, so copy it now.
        lock (_inputLock)
        {
            if (_input.Count + data.Length > MaxBufferedInputBytes)
            {
                // A client sending far more than the game loop reads is flooding; drop it.
                MarkClosed();
                return;
            }

            foreach (var b in data)
                _input.Enqueue(b);
        }
    }

    private void OnWindowChange(int width, int height)
    {
        if (width <= 0 || height <= 0)
            return;

        WindowSize = (width, height);
        WindowSizeChanged?.Invoke(width, height);
    }

    private int Read(byte[] buffer, int offset, int count)
    {
        lock (_inputLock)
        {
            var n = Math.Min(count, _input.Count);
            for (var i = 0; i < n; i++)
                buffer[offset + i] = _input.Dequeue();
            return n;
        }
    }

    private void Write(ReadOnlySpan<byte> data)
    {
        if (_closed || data.IsEmpty)
            return;

        // A client that does not keep up fills the queue; disconnect it rather than wait for it.
        if (!_output.Writer.TryWrite(data.ToArray()))
            MarkClosed();
    }

    private async Task PumpOutputAsync()
    {
        try
        {
            await foreach (var chunk in _output.Reader.ReadAllAsync())
                await _channel.SendDataAsync(chunk);
        }
        catch
        {
            // The channel or session went away while sending.
            MarkClosed();
        }
    }

    private void MarkClosed()
    {
        _closed = true;
        _output.Writer.TryComplete();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
            return;

        // Let what is queued (such as a goodbye message) go out, then close the channel.
        _output.Writer.TryComplete();
        _ = Task.Run(async () =>
        {
            try
            {
                await _outputPump;
                await _channel.SendCloseAsync();
            }
            catch
            {
                // Already closed.
            }

            Closed?.Invoke();
        });
    }

    private sealed class PipeStream(SshTransport owner) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => owner.Read(buffer, offset, count);

        public override void Write(byte[] buffer, int offset, int count) => owner.Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer) => owner.Write(buffer);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
