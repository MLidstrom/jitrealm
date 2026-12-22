using JitRealm.Mud.Social;
using JitRealm.Mud.Commands.Utility;
using System.Text.Json;
using JitRealm.Mud.Commands.Wizard;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Formatting;
using JitRealm.Mud.Players;
using JitRealm.Mud.Security;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network;

// A player entering and leaving the world, and saving what they take with them.
public sealed partial class GameServer
{
    private async Task SetupPlayerInWorldAsync(ISession session, PlayerAccountData accountData)
    {
        var playerName = accountData.Name;

        try
        {
            // Determine starting location
            var startRoomId = accountData.Location ?? _settings.Paths.StartRoom;

            // Try to load the saved location, fall back to start room
            IRoom startRoom;
            try
            {
                startRoom = await _state.Objects!.LoadAsync<IRoom>(startRoomId, _state);
            }
            catch
            {
                // Fall back to start room if saved location doesn't exist
                startRoom = await _state.Objects!.LoadAsync<IRoom>(_settings.Paths.StartRoom, _state);
            }

            // Process spawns for the room (and any linked rooms)
            await ProcessRoomAndLinkedSpawnsAsync(startRoom);

            // Clone player from blueprint
            var player = await _state.Objects.CloneAsync<IPlayer>(_settings.Paths.PlayerBlueprint, _state);

            // Set up the session
            session.PlayerId = player.Id;
            session.PlayerName = playerName;
            session.IsWizard = accountData.IsWizard;

            // Restore wizard's working directory if saved
            if (accountData.IsWizard && !string.IsNullOrEmpty(accountData.Cwd))
            {
                WizardFilesystem.SetWorkingDir(session.SessionId, accountData.Cwd);
            }

            // Restore player state from saved data
            RestorePlayerState(player.Id, accountData);

            // Set player name via context
            var ctx = CreateContextFor(player.Id);
            if (player is IPlayer playerBase)
            {
                playerBase.SetPlayerName(playerName, ctx);
            }

            // Move player to room
            _state.Containers.Add(startRoom.Id, player.Id);

            // Restore what the player carries
            await _inventory.RestoreAsync(player.Id, accountData);

            // Register session
            _state.Sessions.Add(session);
            _state.Activity.Touch(player.Id, _clock.Now);

            // Call login hook
            player.OnLogin(ctx);
        }
        catch (Exception ex)
        {
            Log.For("Server").LogError(ex, "[{SessionId}] Failed to create player", session.SessionId);
            _loggedInPlayers.Remove(playerName);
            await session.CloseAsync();
            return;
        }

        // Enable split-screen terminal UI for gameplay
        if (session is TelnetSession { SupportsAnsi: true } terminal)
        {
            await terminal.EnableSplitScreenAsync();

            // Enable line editor with command history (up/down arrows)
            terminal.EnableLineEditMode();

            // Initial status bar update
            await UpdateSessionStatusBarAsync(session);
        }

        // Welcome message (now routed through split-screen output area)
        var welcomeMsg = _settings.Server.WelcomeMessage.Replace("{PlayerName}", playerName);
        await session.WriteLineAsync(welcomeMsg);

        // Display MOTD if exists
        await DisplayMotdAsync(session);

        await session.WriteLineAsync("");

        // A posture from the last visit does not carry over
        if (session.PlayerId is { } postureId)
            Posture.Clear(_state.CreateContext(postureId).State);

        // Show initial room
        await ShowRoomAsync(session);

        // A player who has never played gets the welcome guide, once
        if (session.PlayerId is { } newcomerId &&
            _state.Objects?.GetStateStore(newcomerId) is { } newcomerState &&
            Newcomer.ShouldWelcome(newcomerState))
        {
            await session.WriteLineAsync("");
            await session.WriteLineAsync(HelpTopics.Find("start")!);
        }

        // What the village thinks of the player, for the NPCs
        if (_state.Reputation is { } reputation)
            await reputation.RefreshAsync(playerName);

        // Letters that came while the player was away
        if (_state.Mail is { } mail)
        {
            var unread = await mail.UnreadAsync(playerName);
            if (unread > 0)
                await session.WriteLineAsync($"There {(unread == 1 ? "is 1 unread letter" : $"are {unread} unread letters")} waiting for you at the post office.");
        }

        // Show input prompt
        if (session.TerminalUI?.SupportsSplitScreen == true)
        {
            await session.TerminalUI.RenderInputLineAsync("> ");
        }
    }

    /// <summary>
    /// Update the status bar for a session with current player state.
    /// </summary>
    private async Task UpdateSessionStatusBarAsync(ISession session)
    {
        if (session.TerminalUI?.SupportsSplitScreen != true)
            return;

        var playerId = session.PlayerId;
        if (playerId is null) return;

        var player = _state.Objects!.Get<IPlayer>(playerId);
        if (player is null) return;

        var roomId = _state.Containers.GetContainer(playerId);
        var room = roomId is not null ? _state.Objects.Get<IRoom>(roomId) : null;

        // Get combat info if in combat
        string? combatTarget = null;
        int? targetHP = null, targetMaxHP = null;

        if (_state.Combat.IsInCombat(playerId))
        {
            var targetId = _state.Combat.GetCombatTarget(playerId);
            if (targetId is not null)
            {
                var target = _state.Objects.Get<ILiving>(targetId);
                if (target is not null)
                {
                    combatTarget = target.Name;
                    targetHP = target.HP;
                    targetMaxHP = target.MaxHP;
                }
            }
        }

        var statusData = new StatusBarData
        {
            PlayerName = session.PlayerName ?? "Unknown",
            Location = room?.Name ?? "Nowhere",
            HP = player.HP,
            MaxHP = player.MaxHP,
            CombatTarget = combatTarget,
            TargetHP = targetHP,
            TargetMaxHP = targetMaxHP,
            IsWizard = session.IsWizard,
            Level = player.Level
        };

        await session.TerminalUI.UpdateStatusBarAsync(statusData);
    }

    /// <summary>
    /// Display the Message of the Day if it exists.
    /// </summary>
    private async Task DisplayMotdAsync(ISession session)
    {
        var motdPath = Path.Combine(_state.Objects!.WorldRoot, "motd.txt");
        if (File.Exists(motdPath))
        {
            await session.WriteLineAsync("");
            await session.WriteLineAsync(File.ReadAllText(motdPath));
        }
    }

    private void RestorePlayerState(string playerId, PlayerAccountData accountData)
    {
        var stateStore = _state.Objects!.GetStateStore(playerId);
        if (stateStore is null) return;

        foreach (var (key, value) in accountData.State)
        {
            // Convert JsonElement to appropriate type
            object? converted = value.ValueKind switch
            {
                JsonValueKind.Number when value.TryGetInt32(out var i) => i,
                JsonValueKind.Number when value.TryGetInt64(out var l) => l,
                JsonValueKind.Number => value.GetDouble(),
                JsonValueKind.String => value.GetString(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null
            };

            if (converted is not null)
            {
                stateStore.Set(key, converted);
            }
        }
    }

    /// <summary>
    /// Save a player, take them out of the world and close the connection.
    /// </summary>
    private async Task LogOutAsync(ISession session)
    {
        var playerId = session.PlayerId;
        var playerName = session.PlayerName;
        _passwordChanges.Remove(session);

        if (playerId is not null && playerName is not null)
        {
            Log.For("Server").LogInformation("[{SessionId}] {PlayerName} disconnected", session.SessionId, playerName);

            await SavePlayerDataAsync(session, playerId);

            var player = _state.Objects!.Get<IPlayer>(playerId);
            if (player is not null)
            {
                var ctx = CreateContextFor(playerId);
                SafeInvoker.TryInvokeHook(() => player.OnLogout(ctx), $"OnLogout in {playerId}");
            }

            _state.Combat.EndCombat(playerId);
            PartyActions.PlayerGone(_state, playerId, playerName);
            _state.Follows.Forget(playerId);
            _state.Activity.Forget(playerId);
            _state.Reputation?.Forget(playerName);
            _inventory.Remove(playerId);
            _state.Containers.Remove(playerId);
            _loggedInPlayers.Remove(playerName);

            // The player file has just changed; the world on disk should agree with it
            _autoSave.SaveSoon();
        }

        _state.Sessions.Remove(session.SessionId);

        // Also for a connection that is already gone: the socket or SSH channel is still ours to close
        await session.CloseAsync();
    }

    // Players and world in the same tick, so that after a crash they agree on who has what
    private async Task AutoSaveAsync()
    {
        foreach (var session in _state.Sessions.GetAll().ToList())
        {
            if (session.PlayerId is { } playerId)
                await SavePlayerDataAsync(session, playerId);
        }

        try
        {
            await _persistence.SaveAsync(_state);
            Log.For("Persistence").LogInformation("World state saved.");
        }
        catch (Exception ex)
        {
            Log.For("Persistence").LogError(ex, "Failed to save world state.");
        }
    }

    private async Task SavePlayerDataAsync(ISession session, string playerId)
    {
        var playerName = session.PlayerName;
        if (playerName is null) return;

        try
        {
            var saved = await _accounts.UpdateAsync(playerName, accountData =>
            {
                // Update location
                accountData.Location = _state.Containers.GetContainer(playerId);

                // Update state from IStateStore
                var stateStore = _state.Objects!.GetStateStore(playerId);
                if (stateStore is not null)
                {
                    accountData.State.Clear();
                    foreach (var key in stateStore.Keys)
                    {
                        var value = stateStore.Get<object>(key);
                        if (value is not null)
                        {
                            // Convert to JsonElement for storage
                            var json = JsonSerializer.Serialize(value);
                            accountData.State[key] = JsonSerializer.Deserialize<JsonElement>(json);
                        }
                    }
                }

                _inventory.Save(playerId, accountData);

                // Save wizard's current working directory
                if (accountData.IsWizard)
                {
                    accountData.Cwd = WizardFilesystem.GetWorkingDir(session.SessionId);
                }
            });

            if (saved)
                Log.For("Server").LogInformation("[{SessionId}] Saved player data for {PlayerName}", session.SessionId, playerName);
        }
        catch (Exception ex)
        {
            Log.For("Server").LogError(ex, "[{SessionId}] Error saving player data", session.SessionId);
        }
    }
}
