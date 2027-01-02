using System.Collections.Concurrent;
using System.Text.Json;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Network.Web;
using JitRealm.Mud.Social;
using JitRealm.Mud.Spatial;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network;

// Browsers: putting them into the world and telling them what is around them.
public sealed partial class GameServer
{
    private const int StateIntervalMs = 250;

    private WebGateway? _web;

    /// <summary>The port of the web server, once it is running; 0 before that and without one.</summary>
    public int WebPort => _web?.Port ?? 0;

    private WebGateway CreateWebGateway() => new(_settings.Web, _settings.Server.Version,
        new WebServices(_accounts, _authenticator, _registration, _emails, _commandRegistry, EndSession));

    private sealed record EndedSession(string PlayerName, bool DeleteAccount, TaskCompletionSource Done);

    private readonly ConcurrentQueue<EndedSession> _endedSessions = new();

    // Called by the web server's threads
    private Task EndSession(string playerName, bool deleteAccount)
    {
        var ended = new EndedSession(playerName, deleteAccount, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        _endedSessions.Enqueue(ended);
        return ended.Done.Task.WaitAsync(TimeSpan.FromSeconds(30), _cancellationToken);
    }

    private async Task EndSessionsAsync()
    {
        for (var waiting = _endedSessions.Count; waiting > 0 && _endedSessions.TryDequeue(out var ended); waiting--)
        {
            try
            {
                if (_state.Sessions.GetByPlayerName(ended.PlayerName) is { } session)
                {
                    if (session is WebSession browser)
                        browser.Close(WebProtocol.CloseNotAuthenticated, "Log in again.");
                    else
                        await session.WriteLineAsync("You have been logged out. Log in again.");
                    await LogOutAsync(session);
                }
                else if (_loggedInPlayers.Contains(ended.PlayerName))
                {
                    // On the way into the world: caught on a later turn
                    _endedSessions.Enqueue(ended);
                    continue;
                }

                if (ended.DeleteAccount)
                {
                    await _accounts.DeleteAccountAsync(ended.PlayerName);
                    _ = ForgetPlayerAsync(ended.PlayerName);
                }
                ended.Done.TrySetResult();
            }
            catch (Exception ex)
            {
                Log.For("Server").LogError(ex, "Could not end the session of {PlayerName}", ended.PlayerName);
                ended.Done.TrySetException(ex);
            }
        }
    }

    // What the NPCs remember. Not waited for: the database may be slow, and the game goes on meanwhile
    private async Task ForgetPlayerAsync(string playerName)
    {
        try
        {
            await _state.History.ErasePlayerAsync(playerName);
            await _state.Summaries.ErasePlayerAsync(playerName);
        }
        catch (Exception ex)
        {
            Log.For("Memory").LogError(ex, "What the NPCs remember of {PlayerName} could not be erased; use the wizard command for it", playerName);
        }
    }

    private void AcceptWebLogins()
    {
        if (_web is null)
            return;

        foreach (var session in _web.TakePendingLogins())
            OnWebLogin(_web, session);
    }

    /// <summary>A browser whose cookie has been checked. What may have changed since it logged in is checked here.</summary>
    private async void OnWebLogin(WebGateway web, WebSession session)
    {
        try
        {
            var login = session.Login;
            var account = await _accounts.LoadPlayerDataAsync(login.PlayerName);
            if (!session.IsConnected)
                return;

            if (account is null || account.PasswordHash != login.PasswordStamp)
            {
                web.Sessions.Revoke(login.Key);
                session.Close(WebProtocol.CloseNotAuthenticated, "Log in again.");
                return;
            }

            if (_state.BanManager?.IsBanned(account.Name) == true)
            {
                web.Sessions.Revoke(login.Key);
                session.Close(WebProtocol.CloseForbidden, "That player is banned.");
                return;
            }

            if (_loggedInPlayers.Contains(account.Name))
            {
                switch (_state.Sessions.GetByPlayerName(account.Name))
                {
                    // The newest browser takes over: the old connection may be one whose network is
                    // gone without the server having noticed, and would otherwise lock the player out
                    case WebSession { IsConnected: true } old:
                        old.Close(WebProtocol.CloseForbidden, "This account was opened in another tab or device.");
                        web.Requeue(session);
                        break;

                    // A reloaded page can be here before the old connection has been logged out
                    case { IsConnected: false }:
                        web.Requeue(session);
                        break;

                    default:
                        session.Close(WebProtocol.CloseForbidden, "This account is open in another tab or device.");
                        break;
                }

                return;
            }

            session.Send(new AuthMessage(account.Name, account.IsWizard, WebFeatures));
            // Claims the name before it awaits anything
            await CompleteLoginAsync(session, account.Name);
            if (session is { IsConnected: true, PlayerId: { } playerId } && ChosenLook.IsOpen(_state, playerId))
                SendAppearance(session, playerId, first: true);
        }
        catch (Exception ex)
        {
            Log.For("Web").LogError(ex, "[{SessionId}] Login error", session.SessionId);
            await session.CloseAsync();
        }
    }

    /// <summary>Take what browsers have asked about how their players look.</summary>
    private void ProcessAppearances()
    {
        foreach (var session in _state.Sessions.GetAll().ToList())
        {
            // Also what was sent just before the page was closed or loaded again
            if (session is not WebSession { PlayerId: { } playerId } web)
                continue;

            while (web.TryReadAppearance(out var request))
            {
                try
                {
                    HandleAppearance(web, playerId, request!);
                }
                catch (Exception ex)
                {
                    Log.For("Web").LogError(ex, "[{SessionId}] Could not change the appearance", web.SessionId);
                }
            }
        }
    }

    private void HandleAppearance(WebSession session, string playerId, AppearanceRequest request)
    {
        _state.Activity.Touch(playerId, _clock.Now);
        if (request.Skip)
        {
            ChosenLook.Skip(_state, playerId);
            return;
        }

        if (request.Look is not { } look)
        {
            if (!SendAppearance(session, playerId, first: false))
                session.Send(new ErrorMessage("appearance_refused", "Your appearance cannot be changed."));
            return;
        }

        // Every part must be there and be one that can be chosen; hats and the like are not
        var (person, faults) = _state.Looks.Catalog is { } catalog ? Appearance.Read(look, null, catalog) : (new Dictionary<string, string>(), []);
        if (faults.Count > 0 || person.Count != LookCatalog.Keys.Length)
        {
            session.Send(new ErrorMessage("appearance_refused", "You can't look like that."));
            return;
        }

        var hidden = ChosenLook.Save(_state, playerId, person);
        _ = session.WriteLineAsync("Your appearance is saved.");
        foreach (var line in hidden)
            _ = session.WriteLineAsync(line);
    }

    /// <summary>Tell a browser how its player looks and what there is to choose from. False when there is nothing.</summary>
    private bool SendAppearance(WebSession session, string playerId, bool first)
    {
        if (_state.Looks.Catalog is not { } catalog || _state.Looks.PersonOf(_state.Objects!.Get<IMudObject>(playerId)) is not { } person)
            return false;

        session.Send(new AppearanceMessage(Appearance.Write(person), first, LookCatalog.Keys.Select(key =>
        {
            var options = catalog.Choices(key).Select(name => new AppearanceOption(name, catalog.ColoursOf(key, name).Count)).ToList();
            return new AppearancePart(key, options, catalog.ColoursOf(key, options[0].Name).Names.ToList());
        }).ToList()));
        return true;
    }

    private static readonly string[] WebFeatures = ["state", "map", "scene"];

    // Shorter than a step, so that no step of a walk is missed
    private const int SceneIntervalMs = 100;

    // Walks to a door, whose exit is taken on arrival
    private readonly List<(WebSession Session, string PlayerId, string RoomId, string Exit)> _atDoor = new();

    /// <summary>Take what browsers have asked about walking, move everyone who walks, and take the doors reached.</summary>
    private async Task ProcessWalksAsync()
    {
        foreach (var session in _state.Sessions.GetAll().ToList())
        {
            if (session is not WebSession { IsConnected: true, PlayerId: { } playerId } web)
                continue;

            while (web.TryReadWalk(out var request))
            {
                try
                {
                    HandleWalk(web, playerId, request!);
                }
                catch (Exception ex)
                {
                    Log.For("Web").LogError(ex, "[{SessionId}] Could not walk", web.SessionId);
                }
            }
        }

        _state.Walks.Tick();
        _state.Gestures.Tick();

        foreach (var (session, playerId, roomId, exit) in _atDoor.ToList())
        {
            if (!session.IsConnected || _state.Containers.GetContainer(playerId) != roomId || _passwordChanges.TryGetValue(session, out _))
                continue;

            try
            {
                await ProcessCommandAsync(session, "go " + exit);
            }
            catch (Exception ex)
            {
                Log.For("Web").LogError(ex, "[{SessionId}] Could not take the exit {Exit}", session.SessionId, exit);
            }
        }

        _atDoor.Clear();
    }

    // Nothing the browser says is trusted: the cell, the door and the exit are checked against the plan
    private void HandleWalk(WebSession session, string playerId, WalkRequest request)
    {
        var at = _state.Positions.Get(playerId);
        var room = at is null ? null : _state.Objects!.Get<IRoom>(at.RoomId);
        if (at is null || room is null or IQuietRoom || _state.Positions.PlanOf(at.RoomId) is not { } plan)
        {
            session.Send(new ErrorMessage("walk_invalid", "You can't walk there."));
            return;
        }

        if (request.Sit)
        {
            _state.Activity.Touch(playerId, _clock.Now);
            if (Sitting.At(_state, playerId, request.X, request.Y) is { } refused)
                session.Send(new ErrorMessage("sit_refused", refused));
            return;
        }

        if (!session.IsWizard && Posture.Refusal(Posture.PostureOf(_state, playerId), PostureNeeds.Awake) is { } refusal)
        {
            session.Send(new ErrorMessage("walk_refused", refusal));
            return;
        }

        if (request.Turn is { } way)
        {
            _state.Activity.Touch(playerId, _clock.Now);
            if (Turning.By(_state, playerId, right: way == "right") is { } refused)
                session.Send(new ErrorMessage("turn_refused", refused));
            return;
        }

        _state.Activity.Touch(playerId, _clock.Now);
        if (AwayStatus.Clear(_state.CreateContext(playerId).State))
            _ = session.WriteLineAsync("You are no longer away.");

        // Nobody gets up for a place that cannot be walked to
        var possible = request.Direction is not null || (request.Exit is { } door
            ? room.Exits.ContainsKey(door) && !room.HiddenExits.Contains(door)
                && plan.Doors.Any(d => d.Exit == door && d.X == request.X && d.Y == request.Y)
            : plan.IsWalkable(request.X, request.Y));

        // Whoever sits stands up first, beside the seat, and takes the first step from there
        var gotUp = possible && Sitting.GetUpToWalk(_state, playerId);
        if (gotUp)
            at = _state.Positions.Get(playerId) ?? at;

        bool started;
        if (!possible)
        {
            started = false;
        }
        else if (request.Direction is { } direction)
        {
            started = true;
            HandleStep(session, playerId, at, room, plan, direction[..1]);
        }
        else if (request.Exit is { } exit)
        {
            var roomId = at.RoomId;
            started = _state.Walks.Start(playerId, request.X, request.Y,
                () => _atDoor.Add((session, playerId, roomId, exit)), exact: true);
        }
        else
        {
            started = _state.Walks.Start(playerId, request.X, request.Y);
        }

        if (!started)
            session.Send(new ErrorMessage("walk_invalid", "You can't walk there."));
    }

    // One step with an arrow key, "s", "w", "n" or "e". From a door on through it; towards what is in the way one only turns
    private void HandleStep(WebSession session, string playerId, Position at, IRoom room, ReadPlan plan, string way)
    {
        var from = (at.X, at.Y);
        var to = Facing.Beside(from, way);
        var free = plan.CanStep(from, to);
        if (free && !_state.Positions.IsTaken(at.RoomId, to, playerId))
        {
            _state.Walks.Start(playerId, to.X, to.Y);
            return;
        }
        if (_state.Walks.IsWalking(playerId))
            return;

        Turning.To(_state, playerId, way);
        // A key held down asks many times a second; a way out that is refused says so once a second
        var now = Environment.TickCount64;
        if (!free && now >= session.NextDoorAt
            && plan.Doors.FirstOrDefault(d => (d.X, d.Y) == from && Facing.Opposite(plan.WayIn(d)) == way) is { } door
            && room.Exits.ContainsKey(door.Exit) && !room.HiddenExits.Contains(door.Exit))
        {
            session.NextDoorAt = now + 1000;
            _atDoor.Add((session, playerId, at.RoomId, door.Exit));
        }
    }

    /// <summary>
    /// Called just before a player gets text: the figures around have turned when it is read, whenever the last
    /// scene was sent. A new room, and whoever comes or goes, waits for <see cref="PublishWebScenes"/>, as they
    /// may not have been given their place yet.
    /// </summary>
    private void PublishSceneBeforeText(ISession session)
    {
        if (session is not WebSession { IsConnected: true, PlayerId: { } playerId, Scene: { } known } web)
            return;

        try
        {
            if (SceneBuilder.Capture(_state, playerId) is not { } scene || !scene.SameRoomAs(known)
                || !scene.Entities.Select(e => e.Id).ToHashSet().SetEquals(known.Entities.Select(e => e.Id))
                || SceneBuilder.Diff(known, scene) is not { } update)
                return;
            web.Send(update);
            web.Scene = scene;
        }
        catch (Exception ex)
        {
            Log.For("Web").LogError(ex, "[{SessionId}] Could not build the scene", web.SessionId);
        }
    }

    /// <summary>Send each browser what has changed in the scene around its player.</summary>
    private void PublishWebScenes()
    {
        if (_web is null)
            return;

        var now = Environment.TickCount64;
        foreach (var session in _state.Sessions.GetAll())
        {
            if (session is not WebSession { IsConnected: true, PlayerId: { } playerId } web || now < web.NextSceneAt)
                continue;
            web.NextSceneAt = now + SceneIntervalMs;

            try
            {
                var scene = SceneBuilder.Capture(_state, playerId);
                if (scene is null)
                {
                    if (web.Scene is not null)
                        web.Send(new SceneMessage(null));
                }
                else if (web.Scene is null || !scene.SameRoomAs(web.Scene))
                {
                    web.Send(new SceneMessage(SceneBuilder.Build(_state, scene)));
                }
                else if (SceneBuilder.Diff(web.Scene, scene) is { } update)
                {
                    web.Send(SceneBuilder.WithWaysOut(_state, web.Scene, update));
                }

                web.Scene = scene;
            }
            catch (Exception ex)
            {
                // World code can fail; the others and the game go on
                Log.For("Web").LogError(ex, "[{SessionId}] Could not build the scene", web.SessionId);
                web.NextSceneAt = now + 10_000;
            }
        }
    }

    /// <summary>Send each browser its surroundings when they have changed, at most four times a second.</summary>
    private void PublishWebState()
    {
        if (_web is null)
            return;

        var now = Environment.TickCount64;
        foreach (var session in _state.Sessions.GetAll())
        {
            if (session is not WebSession { IsConnected: true, PlayerId: not null } web || now < web.NextStateAt)
                continue;
            web.NextStateAt = now + StateIntervalMs;

            try
            {
                var json = JsonSerializer.Serialize(WebStateBuilder.Build(_state, web), WebProtocol.Json);
                if (json == web.LastState)
                    continue;

                web.LastState = json;
                using var document = JsonDocument.Parse(json);
                web.Send(new StateMessage(++web.StateRevision, document.RootElement.Clone()));
            }
            catch (Exception ex)
            {
                // World code can fail; the others and the game go on
                Log.For("Web").LogError(ex, "[{SessionId}] Could not build the state", web.SessionId);
                web.NextStateAt = now + 10_000;
            }
        }
    }
}
