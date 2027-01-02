using System.Collections.Concurrent;
using System.Net;
using FxSsh;
using FxSsh.Logging;
using FxSsh.Services;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using Microsoft.Extensions.Logging;
using FxLog = FxSsh.Logging.Log;
using FxLogLevel = FxSsh.Logging.LogLevel;
using MudLog = JitRealm.Mud.Diagnostics.Log;

namespace JitRealm.Mud.Network.Ssh;

/// <summary>
/// A player who has logged in over SSH and asked for a shell.
/// </summary>
/// <param name="NeedsAddress">The player has no email address yet and must give one before playing.</param>
public sealed record SshLogin(SshTransport Transport, string PlayerName, bool NeedsAddress = false);

/// <summary>
/// Accepts SSH connections. Players log in with their email address and password; the only thing a
/// connection may then do is open one interactive shell, which becomes a game session.
/// Everything else SSH can do (commands, file transfer, port forwarding, environment) is refused.
/// </summary>
public sealed class SshListener : IDisposable
{
    private sealed class ConnectionState
    {
        public int Failures;
        public LoginAttempt? LoggedIn;
        public int KeyAttempts;
        public bool ShellOpened;
        public (int Width, int Height) WindowSize = (80, 24);
        public Timer? LoginTimer;
    }

    private const int MaxKeyAttempts = 20;

    private readonly SshSettings _settings;
    private readonly PlayerAuthenticator _authenticator;
    private readonly string _siteUrl;
    private readonly SshServer _server;
    private readonly ConcurrentQueue<SshLogin> _pending = new();
    private int _connections;
    private readonly AddressCounter _addresses;
    private bool _disposed;

    /// <param name="siteUrl">The web client, where accounts are created.</param>
    public SshListener(SshSettings settings, SshHostKey hostKey, PlayerAuthenticator authenticator, string siteUrl)
    {
        _siteUrl = siteUrl;
        _settings = settings;
        _authenticator = authenticator;
        _addresses = new AddressCounter(settings.MaxConnectionsPerAddress);
        Address = TelnetServer.ParseBindAddress(settings.BindAddress, Console.WriteLine);

        FxLog.Configure(new LogOptions { MinLevel = FxLogLevel.Info, Sink = new LogSink() });

        _server = new SshServer(new StartingInfo(Address, settings.Port, "SSH-2.0-JitRealm"))
        {
            Limits = new SessionLimits { MaximumChannels = 1 }
        };
        _server.AddHostKey(SshHostKey.Algorithm, hostKey.Pem);
        _server.ConnectionAccepted += OnConnectionAccepted;
    }

    public IPAddress Address { get; }

    public int Port => _settings.Port;

    public void Start() => _server.Start();

    public void Stop() => _server.Stop();

    /// <summary>
    /// Hand over players who have finished logging in. Call from the game loop: connections are
    /// served on other threads, but the game is not safe to touch from them.
    /// </summary>
    public IEnumerable<SshLogin> TakePendingLogins()
    {
        while (_pending.TryDequeue(out var login))
            yield return login;
    }

    private void OnConnectionAccepted(object? sender, Session session)
    {
        var address = (session.RemoteEndPoint as IPEndPoint)?.Address.ToString();

        if (Interlocked.Increment(ref _connections) > _settings.MaxConnections)
        {
            MudLog.For("Ssh").LogWarning("Refused {Address}: too many connections", address);
            Refuse(session, "Too many connections.");
            Interlocked.Decrement(ref _connections);
            return;
        }

        if (!_addresses.TryAdd(address))
        {
            MudLog.For("Ssh").LogWarning("Refused {Address}: too many connections from one address", address);
            Refuse(session, "Too many connections from your address.");
            Interlocked.Decrement(ref _connections);
            return;
        }

        var state = new ConnectionState();
        state.LoginTimer = new Timer(_ =>
        {
            MudLog.For("Ssh").LogInformation("Closing {Address}: login took too long", address);
            session.Disconnect(DisconnectReason.ByApplication, "Login timed out.");
        }, null, TimeSpan.FromSeconds(_settings.LoginTimeoutSeconds), Timeout.InfiniteTimeSpan);

        session.Disconnected += (_, _) =>
        {
            Interlocked.Decrement(ref _connections);
            _addresses.Remove(address);
            state.LoginTimer?.Dispose();
        };

        session.ServiceRegistered += (_, service) =>
        {
            switch (service)
            {
                case UserAuthService auth:
                    auth.UserAuth += (_, e) => OnUserAuth(session, state, address, e);
                    break;

                case ConnectionService connection:
                    connection.PtyReceived += (_, e) => state.WindowSize = ((int)e.WidthChars, (int)e.HeightRows);
                    connection.CommandOpened += (_, e) => OnCommandOpened(session, state, address, e);
                    // Not subscribed on purpose, so they are refused: SubsystemRequested (SFTP),
                    // EnvReceived, TcpForwardRequest and TcpForwardRequestReceived.
                    break;
            }
        };
    }

    // FxSsh fails with a NullReferenceException when a session is disconnected while it is being
    // announced, so wait until it has started. Nothing is subscribed, so it cannot log in meanwhile.
    private static void Refuse(Session session, string reason) =>
        _ = Task.Delay(TimeSpan.FromMilliseconds(250))
            .ContinueWith(_ => session.Disconnect(DisconnectReason.TooManyConnections, reason), TaskScheduler.Default);

    // The user name is an email address, so it is never logged; the player's name is, once it is known
    private void OnUserAuth(Session session, ConnectionState state, string? address, UserAuthArgs e)
    {
        // How accounts were once created
        if (string.Equals(e.Username, PlayerAccountService.ReservedRegistrationName, StringComparison.OrdinalIgnoreCase))
        {
            e.Result = false;
            session.Disconnect(DisconnectReason.ByApplication, $"Create your account in the web client: {_siteUrl}");
            return;
        }

        if (e.AuthMethod == "publickey" && e.Key is not null)
        {
            // FxSsh has already checked the client's signature, so the client owns this key.
            // Clients often offer several keys before a password; those misses are not counted
            // as guesses, but each connection gets a limited number of them.
            if (++state.KeyAttempts > MaxKeyAttempts)
            {
                session.Disconnect(DisconnectReason.ByApplication, "Too many keys offered.");
                e.Result = false;
                return;
            }

            // FxSsh reads e.Result as soon as this handler returns, so the check cannot be awaited
            var byKey = _authenticator.AuthenticateKeyAsync(e.Username ?? "", e.Key, address).GetAwaiter().GetResult();
            e.Result = byKey.Result == LoginResult.Success;
            if (e.Result)
            {
                state.LoggedIn = byKey;
                MudLog.For("Ssh").LogInformation("{Address}: {Player} logged in with a key", address, byKey.PlayerName);
            }
            else if (byKey.Result == LoginResult.Banned)
                MudLog.For("Ssh").LogWarning("{Address}: {Player} is banned, key login refused", address, byKey.PlayerName);
            else if (byKey.Result == LoginResult.Throttled)
                session.Disconnect(DisconnectReason.ByApplication, "Too many failed login attempts.");
            return;
        }

        // "none" and anything else are refused without counting as a guess.
        if (e.AuthMethod != "password" || e.Password is null)
        {
            e.Result = false;
            return;
        }

        // The login check reads the account file and hashes the password; this runs on a worker
        // thread of the SSH server, not on the game loop. It cannot be awaited: FxSsh reads
        // e.Result as soon as this handler returns.
        var result = _authenticator.AuthenticateAsync(e.Username ?? "", e.Password, address).GetAwaiter().GetResult();
        e.Result = result.Result == LoginResult.Success;

        if (e.Result)
        {
            state.LoggedIn = result;
            MudLog.For("Ssh").LogInformation("{Address}: {Player} logged in", address, result.PlayerName);
            return;
        }

        MudLog.For("Ssh").LogWarning("{Address}: failed login ({Result})", address, result.Result);
        if (++state.Failures >= _settings.MaxAuthAttempts || result.Result == LoginResult.Throttled)
            session.Disconnect(DisconnectReason.ByApplication, "Too many failed login attempts.");
    }

    private void OnCommandOpened(Session session, ConnectionState state, string? address, CommandRequestedArgs e)
    {
        // One interactive shell per connection. Commands ("exec") and everything else are refused
        // by leaving Agreed false.
        if (e.ShellType != "shell" || state.ShellOpened || e.AttachedUserAuthArgs is null
            || state.LoggedIn is not { PlayerName: { } player } login)
        {
            MudLog.For("Ssh").LogWarning("{Address}: refused {Type} request", address, e.ShellType);
            return;
        }

        state.ShellOpened = true;
        e.Agreed = true;

        // Only now, with a shell for the game to watch over, may the connection stay
        state.LoginTimer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        // A connection has no other use than its shell, so it must not outlive it
        var transport = new SshTransport(e.Channel, address, state.WindowSize);
        transport.Closed += () => session.Disconnect(DisconnectReason.ByApplication, "Goodbye.");
        _pending.Enqueue(new SshLogin(transport, player, login.NeedsAddress));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        // FxSsh waits for its accept loop and its sessions when it is disposed, and on a busy machine that
        // has been seen to take far too long. Shutdown must not hang on it, so wait for a while and go on.
        var stopping = Task.Run(() => _server.Dispose());
        if (!stopping.Wait(DisposeTimeout))
            MudLog.For("SshServer").LogWarning("The SSH server did not stop within {Seconds} s; shutting down anyway.", DisposeTimeout.TotalSeconds);
    }

    private static readonly TimeSpan DisposeTimeout = TimeSpan.FromSeconds(5);

    private sealed class LogSink : ILogSink
    {
        public void Write(FxLogLevel level, string message, Exception? exception)
        {
            var mapped = level switch
            {
                FxLogLevel.Trace => Microsoft.Extensions.Logging.LogLevel.Trace,
                FxLogLevel.Debug => Microsoft.Extensions.Logging.LogLevel.Debug,
                FxLogLevel.Info => Microsoft.Extensions.Logging.LogLevel.Information,
                FxLogLevel.Warn => Microsoft.Extensions.Logging.LogLevel.Warning,
                FxLogLevel.Fail => Microsoft.Extensions.Logging.LogLevel.Error,
                _ => Microsoft.Extensions.Logging.LogLevel.Critical
            };
            MudLog.For("SshServer").Log(mapped, exception, "{Message}", message);
        }
    }
}
