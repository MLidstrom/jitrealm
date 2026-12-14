using JitRealm.Mud.Social;
using System.Diagnostics;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Network.Ssh;
using JitRealm.Mud.Persistence;
using JitRealm.Mud.Players;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network;

/// <summary>
/// Main game server handling multi-player connections.
/// </summary>
public sealed partial class GameServer
{
    private readonly WorldState _state;
    private readonly WorldStatePersistence _persistence;
    private readonly TelnetServer _telnet;
    private readonly DriverSettings _settings;
    private readonly PlayerAccountService _accounts;
    private readonly PlayerAuthenticator _authenticator;
    private SshListener? _ssh;
    private int _sshSessionCounter;
    private readonly IClock _clock;
    private readonly LocalCommandDispatcher _localCommands;
    private readonly CommandRegistry _commandRegistry;
    private readonly TelnetCommandDispatcher _commandDispatcher;
    private bool _running;
    private CancellationToken _cancellationToken;

    /// <summary>
    /// Track logged-in player names to prevent duplicate logins.
    /// </summary>
    private readonly HashSet<string> _loggedInPlayers = new(StringComparer.OrdinalIgnoreCase);

    private readonly PlayerInventory _inventory;
    private readonly AutoSaveSchedule _autoSave;

    public GameServer(WorldState state, WorldStatePersistence persistence, DriverSettings settings)
    {
        _state = state;
        _inventory = new PlayerInventory(state);
        _persistence = persistence;
        _settings = settings;
        _clock = state.Clock;
        _autoSave = new AutoSaveSchedule(settings.GameLoop, _clock);
        _accounts = new PlayerAccountService(settings);
        state.Mail = new MailService(_accounts);
        state.Fame = new HallOfFame(_accounts);
        state.Reputation = new ReputationService(_accounts);
        _authenticator = new PlayerAuthenticator(_accounts, () => state.BanManager, new LoginThrottle());
        _localCommands = new LocalCommandDispatcher(state);
        _commandRegistry = CommandFactory.CreateRegistry();
        _commandDispatcher = new TelnetCommandDispatcher(state, _commandRegistry, CreateContextFor);
        _telnet = new TelnetServer(settings.Server.Port, TelnetServer.ParseBindAddress(settings.Server.BindAddress, warning => Log.For("Server").LogWarning("{Warning}", warning)));

        _telnet.OnClientConnected += OnClientConnected;

        // Register immediate message delivery for async LLM responses
        _state.Messages.ImmediateDeliveryHandler = DeliverMessageImmediately;
    }

    /// <summary>
    /// Deliver a message immediately when enqueued (used for async LLM responses).
    /// Returns true if delivered (skip queue), false to queue for later.
    /// </summary>
    private bool DeliverMessageImmediately(MudMessage msg)
    {
        var delivered = false;

        switch (msg.Type)
        {
            case MessageType.Tell:
            case MessageType.Notice:
                // Direct message to a player
                var targetSession = msg.ToId is not null
                    ? _state.Sessions.GetByPlayerId(msg.ToId)
                    : null;
                if (targetSession is not null && !IgnoreList.Blocks(_state, msg.ToId, msg.FromId))
                {
                    var formatted = msg.Type == MessageType.Notice
                        ? msg.Content
                        : $"{GetObjectName(msg.FromId)} tells you: {msg.Content}";
                    _ = targetSession.WriteLineAsync(formatted);
                    delivered = true;
                }
                break;

            case MessageType.Say:
            case MessageType.Emote:
                // Room broadcast
                if (msg.RoomId is not null)
                {
                    var formatted = msg.Type == MessageType.Say
                        ? $"{GetObjectName(msg.FromId)} says: {msg.Content}"
                        : $"{GetObjectName(msg.FromId)} {msg.Content}";

                    var sessions = _state.Sessions.GetSessionsInRoom(msg.RoomId, _state.Containers.GetContainer);
                    foreach (var session in sessions)
                    {
                        // Don't echo room messages back to the sender
                        if (session.PlayerId == msg.FromId) continue;
                        if (IgnoreList.Blocks(_state, session.PlayerId, msg.FromId)) continue;
                        _ = session.WriteLineAsync(formatted);
                        delivered = true;
                    }
                }
                break;
        }

        return delivered;
    }

    public int Port => _telnet.Port;

    /// <summary>
    /// Where the game loop is, as a short text. Only for diagnosing a server that does not stop in time.
    /// </summary>
    public string Stage { get; private set; } = "not started";

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        if (!_settings.Server.TelnetEnabled && !_settings.Ssh.Enabled)
            throw new InvalidOperationException("Server.TelnetEnabled is false and Ssh.Enabled is false: there is no way to connect.");

        if (_settings.Server.TelnetEnabled)
            _telnet.Start();
        _running = true;
        _cancellationToken = cancellationToken;
        StartSsh();

        Log.For("Server").LogInformation("{MudName} v{Version} - Multi-user server", _settings.Server.MudName, _settings.Server.Version);
        if (_settings.Server.TelnetEnabled)
        {
            Log.For("Server").LogInformation("Listening on {Address}:{Port}...", _telnet.Address, _telnet.Port);
            if (TelnetServer.PlaintextWarning(_telnet.Address) is { } plaintextWarning)
                Log.For("Server").LogWarning("{Warning}", plaintextWarning);
        }
        else
        {
            Log.For("Server").LogInformation("Telnet is disabled (Server.TelnetEnabled=false).");
        }
        Log.For("Server").LogInformation("Players directory: {Directory}", _accounts.PlayersDirectory);
        Log.For("Server").LogInformation("Press Ctrl+C to stop.");

        // Edited world files take effect while the server runs
        using var watcher = new WorldWatcher(_state.Objects!.WorldRoot);

        try
        {
            while (_running && !cancellationToken.IsCancellationRequested)
            {
                var tickStart = Stopwatch.GetTimestamp();

                Stage = "accepting connections";
                // Accept any pending connections
                if (_settings.Server.TelnetEnabled)
                    await _telnet.AcceptPendingConnectionsAsync();
                if (_ssh is not null)
                {
                    foreach (var login in _ssh.TakePendingLogins())
                        OnSshLogin(login);
                }

                Stage = "applying world changes";
                await ApplyWorldChangesAsync(watcher);

                Stage = "heartbeats";
                // Process heartbeats (world-wide)
                var hbStart = Stopwatch.GetTimestamp();
                var dueHeartbeats = ProcessHeartbeats();
                var hbTicks = Stopwatch.GetTimestamp() - hbStart;

                // Process callouts (world-wide)
                var coStart = Stopwatch.GetTimestamp();
                var dueCallouts = ProcessCallOuts();
                var coTicks = Stopwatch.GetTimestamp() - coStart;

                // Process combat rounds (world-wide)
                var combatStart = Stopwatch.GetTimestamp();
                ProcessCombat();
                var combatTicks = Stopwatch.GetTimestamp() - combatStart;

                Stage = "session input";
                // Process input from all sessions
                var inputStart = Stopwatch.GetTimestamp();
                await ProcessAllSessionsAsync();
                var inputTicks = Stopwatch.GetTimestamp() - inputStart;

                Stage = "delivering messages";
                // Deliver messages to sessions
                var deliverStart = Stopwatch.GetTimestamp();
                DeliverMessages();
                var deliverTicks = Stopwatch.GetTimestamp() - deliverStart;

                Stage = "logging out lost connections";
                // Log out players whose connection is gone
                foreach (var session in _state.Sessions.GetAll().Where(s => !s.IsConnected).ToList())
                {
                    await LogOutAsync(session);
                }

                Stage = "autosave";
                if (_autoSave.TakeDue())
                    await AutoSaveAsync();

                // Small delay to prevent busy-loop
                var totalTicks = Stopwatch.GetTimestamp() - tickStart;
                _state.Metrics.RecordTick(
                    heartbeatsTicks: hbTicks,
                    dueHeartbeats: dueHeartbeats,
                    calloutsTicks: coTicks,
                    dueCallouts: dueCallouts,
                    combatTicks: combatTicks,
                    inputTicks: inputTicks,
                    deliverTicks: deliverTicks,
                    totalTicks: totalTicks);

                Stage = "waiting for the next tick";
                await Task.Delay(_settings.GameLoop.LoopDelayMs, cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
        finally
        {
            _running = false;
            foreach (var session in _state.Sessions.GetAll().ToList())
            {
                Stage = $"shutdown: logging out {session.PlayerName}";
                await LogOutAsync(session);
            }
            Stage = "shutdown: stopping telnet";
            _telnet.Stop();
            Stage = "shutdown: disposing ssh";
            _ssh?.Dispose();
            Stage = "stopped";
            Log.For("Server").LogInformation("Server stopped.");
        }
    }

    public void Stop()
    {
        _running = false;
    }

    private void BroadcastToRoom(string roomId, string message, ISession? exclude = null)
    {
        var sessions = _state.Sessions.GetSessionsInRoom(roomId, _state.Containers.GetContainer);
        foreach (var session in sessions)
        {
            if (session == exclude) continue;
            _ = session.WriteLineAsync(message);
        }
    }

    private MudContext CreateContextFor(string objectId)
    {
        return _state.CreateContext(objectId);
    }

    private string GetObjectName(string objectId)
    {
        // First check if it's a player - use their name from session
        var session = _state.Sessions.GetByPlayerId(objectId);
        if (session?.PlayerName is not null)
            return session.PlayerName;

        var obj = _state.Objects!.Get<IMudObject>(objectId);
        if (obj is ILiving living && obj is not IPlayer)
            return living.ShortDescription;

        return obj?.Name ?? objectId;
    }
}
