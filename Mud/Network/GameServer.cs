using System.Diagnostics;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Mailing;
using JitRealm.Mud.Network.Ssh;
using JitRealm.Mud.Persistence;
using JitRealm.Mud.Players;
using JitRealm.Mud.Social;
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
    private readonly PlayerRegistration _registration;
    private readonly AccountEmails _emails;
    private readonly EmailOutbox _outbox;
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

    /// <summary>Open telnet connections, logged in or not, for the connection limit.</summary>
    private readonly List<TelnetSession> _telnetConnections = new();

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
        state.Fame = new HallOfFame(_accounts, state.AdventureEnabled);
        state.Reputation = new ReputationService(_accounts);
        _authenticator = new PlayerAuthenticator(_accounts, () => state.BanManager, new LoginThrottle(),
            registrationsPerHour: settings.Player.MaxRegistrationsPerHour, addressRequired: settings.EmailAvailable);
        _outbox = EmailOutbox.Create(settings.Email);
        _emails = new AccountEmails(_accounts, new TicketStore(Path.Combine(_accounts.PlayersDirectory, "emails", "tickets.dat")), _outbox,
            new EmailQuota(settings.Email.MaxPerAddressPerDay, settings.Email.MaxPerSourcePerDay, settings.Email.MaxPerDay),
            new AccountMail(settings.SiteUrl), settings.EmailAvailable);
        _registration = new PlayerRegistration(_accounts, _authenticator, _emails, settings.Server.ReservedNames, settings.Player.AllowRegistration);
        _localCommands = new LocalCommandDispatcher(state);
        _commandRegistry = CommandFactory.CreateRegistry(state.AdventureEnabled);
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
                    var formatted = MessageText.Render(_state, msg, msg.ToId);
                    PublishSceneBeforeText(targetSession);
                    _ = targetSession.WriteLineAsync(formatted);
                    delivered = true;
                }
                break;

            case MessageType.Say:
            case MessageType.Emote:
                // Room broadcast
                if (msg.RoomId is not null)
                {
                    var formatted = MessageText.Render(_state, msg);

                    var sessions = _state.Sessions.GetSessionsInRoom(msg.RoomId, _state.Containers.GetContainer);
                    foreach (var session in sessions)
                    {
                        // Don't echo room messages back to the sender
                        if (session.PlayerId == msg.FromId) continue;
                        if (IgnoreList.Blocks(_state, session.PlayerId, msg.FromId)) continue;
                        PublishSceneBeforeText(session);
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
        if (!_settings.Server.TelnetEnabled && !_settings.Ssh.Enabled && !_settings.Web.Enabled)
            throw new InvalidOperationException("There is no way to connect: start with --web, or set Ssh.Enabled=true. Telnet is off (Server.TelnetEnabled=false) because it is not encrypted.");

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
        if (_settings.Web.Enabled && !_settings.EmailAvailable)
            Log.For("Email").LogWarning("No mail can be sent (Email.Delivery is not \"smtp\"), so nobody can create an account and players without an address log in with their name.");
        else if (_settings.Web.Enabled && !_settings.Email.UsesSmtp)
            Log.For("Email").LogInformation("Mail is not sent but written to {Directory}", DataPath.Resolve(_settings.Email.OutboxDirectory));
        await using var outbox = _outbox;
        await using var web = _web = _settings.Web.Enabled ? CreateWebGateway() : null;
        if (web is not null)
            await web.StartAsync();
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
                // Before new logins: a player who has just chosen a new password comes back at once
                await EndSessionsAsync();
                AcceptWebLogins();

                Stage = "applying world changes";
                await ApplyWorldChangesAsync(watcher);
                await ReportFloorPlanFaultsAsync();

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

                ProcessAppearances();
                await ProcessWalksAsync();

                Stage = "session input";
                // Process input from all sessions
                var inputStart = Stopwatch.GetTimestamp();
                await ProcessAllSessionsAsync();
                var inputTicks = Stopwatch.GetTimestamp() - inputStart;

                CheckIdlePlayers();

                Stage = "delivering messages";
                // Deliver messages to sessions
                var deliverStart = Stopwatch.GetTimestamp();
                DeliverMessages();
                PublishWebState();
                PublishWebScenes();
                var deliverTicks = Stopwatch.GetTimestamp() - deliverStart;

                Stage = "logging out lost connections";
                // Log out players whose connection is gone
                foreach (var session in _state.Sessions.GetAll().Where(s => !s.IsConnected).ToList())
                {
                    await LogOutAsync(session);
                }

                _state.Usage?.Tick();
                _state.Summaries.Tick();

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
                (session as Web.WebSession)?.Close(Web.WebProtocol.CloseGoingAway, "The server is stopping.");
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

    private MudContext CreateContextFor(string objectId)
    {
        return _state.CreateContext(objectId);
    }
}
