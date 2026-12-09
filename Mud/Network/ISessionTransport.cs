namespace JitRealm.Mud.Network;

/// <summary>
/// The byte pipe under a text session: a TCP connection today, an SSH channel next.
/// The session polls it from the game loop, so reading must never block.
/// </summary>
public interface ISessionTransport : IDisposable
{
    /// <summary>
    /// True while the other end is still connected.
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// Number of bytes that can be read right now without waiting.
    /// </summary>
    int Available { get; }

    /// <summary>
    /// Where to read and write bytes. Read only when <see cref="Available"/> is above zero.
    /// </summary>
    Stream Stream { get; }

    /// <summary>
    /// Address of the other end, or null when it is not known. Used to limit password guessing.
    /// </summary>
    string? RemoteAddress { get; }

    /// <summary>
    /// Raised when the client resizes its terminal (width, height in characters).
    /// </summary>
    event Action<int, int>? WindowSizeChanged;

    /// <summary>
    /// True when the peer speaks the telnet protocol, so option negotiation (IAC) is read
    /// and sent. False for transports such as SSH that carry plain text only.
    /// </summary>
    bool SpeaksTelnet { get; }
}
