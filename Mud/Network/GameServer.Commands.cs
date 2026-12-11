using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Players;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network;

// What players type: input from the sessions and the commands that need the server itself.
public sealed partial class GameServer
{
    private async Task ProcessAllSessionsAsync()
    {
        foreach (var session in _state.Sessions.GetAll())
        {
            if (!session.IsConnected) continue;

            try
            {
                var input = await session.ReadLineAsync();
                if (input is null) continue;

                if (_passwordChanges.TryGetValue(session, out var passwordChange))
                {
                    await ContinuePasswordChangeAsync(session, passwordChange, input);
                    continue;
                }

                if (string.IsNullOrWhiteSpace(input))
                {
                    // After Enter on an empty line, reset the split-screen input prompt.
                    await RenderPromptAsync(session);
                    continue;
                }

                await ProcessCommandAsync(session, input.Trim());

                // After handling a command, reset the split-screen input prompt
                // (unless the command is waiting for a password).
                if (!_passwordChanges.TryGetValue(session, out _))
                    await RenderPromptAsync(session);
            }
            catch (Exception ex)
            {
                Log.For("Server").LogError(ex, "[{SessionId}] Error", session.SessionId);
            }
        }
    }

    // The password dialog spans several lines, so it waits here between game ticks
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<ISession, PasswordChange> _passwordChanges = new();

    private async Task ContinuePasswordChangeAsync(ISession session, PasswordChange passwordChange, string line)
    {
        var reply = await passwordChange.AdvanceAsync(line);

        if (reply.Message is not null)
            await session.WriteLineAsync(reply.Message);

        if (reply.Prompt is not null)
        {
            await session.WriteAsync(reply.Prompt);
            return;
        }

        session.HideInput = false;
        _passwordChanges.Remove(session);
        await RenderPromptAsync(session);
    }

    private static Task RenderPromptAsync(ISession session)
    {
        if (session.TerminalUI?.SupportsSplitScreen == true)
            return session.TerminalUI.RenderInputLineAsync("> ");

        return Task.CompletedTask;
    }

    private async Task ProcessCommandAsync(ISession session, string input)
    {
        var parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var cmd = parts[0].ToLowerInvariant();
        var playerId = session.PlayerId;
        var playerName = session.PlayerName ?? "Someone";

        if (playerId is null)
        {
            await session.WriteLineAsync("Error: No player associated with this session.");
            return;
        }

        var playerLocation = _state.Containers.GetContainer(playerId);

        // Try the unified command registry first
        if (await _commandDispatcher.TryExecuteAsync(session, cmd, parts.Skip(1).ToArray()))
        {
            // Command handled by registry - deliver any messages
            DeliverMessages();
            return;
        }

        // Telnet-specific commands not in the registry
        switch (cmd)
        {
            case "password":
                await session.WriteAsync(PasswordChange.FirstPrompt);
                session.HideInput = true;
                _passwordChanges.Add(session, new PasswordChange(_accounts, playerName));
                return;

            case "sshkey":
                await HandleSshKeyCommandAsync(session, playerName, parts.Skip(1).ToArray());
                return;

            case "quit":
            case "exit":
            case "q":
                await LogOutAsync(session);
                break;

            default:
                // Try local commands from room/inventory/equipment before "Unknown command"
                if (playerId != null)
                {
                    var handled = await _localCommands.TryExecuteAsync(
                        playerId,
                        cmd,
                        parts.Skip(1).ToArray(),
                        objId => CreateContextFor(objId));

                    if (handled)
                        break;
                }
                await session.WriteLineAsync("Unknown command. Type 'help' for a list of commands.");
                break;
        }
    }

    /// <summary>
    /// sshkey list | add &lt;key line&gt; | remove &lt;number&gt;: the keys that may log this player in over SSH.
    /// </summary>
    private async Task HandleSshKeyCommandAsync(ISession session, string playerName, string[] args)
    {
        const string usage = "Usage: sshkey list | sshkey add <algorithm> <key> [comment] | sshkey remove <number>";
        var sub = args.Length > 0 ? args[0].ToLowerInvariant() : "list";

        switch (sub)
        {
            case "list":
            {
                var keys = await _accounts.GetSshKeysAsync(playerName);
                if (keys.Count == 0)
                {
                    await session.WriteLineAsync("No SSH keys. Add one with: sshkey add <the line from your .pub file>");
                    return;
                }
                for (var i = 0; i < keys.Count; i++)
                    await session.WriteLineAsync($"{i + 1}. {keys[i].Algorithm} {keys[i].Fingerprint} {keys[i].Comment}".TrimEnd());
                return;
            }

            case "add" when args.Length >= 3:
            {
                var error = await _accounts.AddSshKeyAsync(playerName, string.Join(' ', args.Skip(1)));
                await session.WriteLineAsync(error is null ? "Key added. It can now be used to log in over SSH." : $"Error: {error}");
                if (error is null)
                    Log.For("Server").LogInformation("[{SessionId}] {PlayerName} added an SSH key", session.SessionId, playerName);
                return;
            }

            case "remove" when args.Length == 2 && int.TryParse(args[1], out var number):
            {
                var removed = await _accounts.RemoveSshKeyAsync(playerName, number);
                await session.WriteLineAsync(removed ? "Key removed." : "There is no key with that number.");
                if (removed)
                    Log.For("Server").LogInformation("[{SessionId}] {PlayerName} removed an SSH key", session.SessionId, playerName);
                return;
            }

            default:
                await session.WriteLineAsync(usage);
                return;
        }
    }

    /// <summary>
    /// Process spawns for a room and any linked rooms it declares.
    /// </summary>
    private async Task ProcessRoomAndLinkedSpawnsAsync(IRoom room)
    {
        // Process spawns for the main room
        await _state.ProcessSpawnsAsync(room.Id, _clock);

        // Check if this room has linked rooms that also need loading
        if (room is IHasLinkedRooms hasLinkedRooms)
        {
            foreach (var linkedRoomId in hasLinkedRooms.LinkedRooms)
            {
                var linkedRoom = await _state.Objects!.LoadAsync<IRoom>(linkedRoomId, _state);
                await _state.ProcessSpawnsAsync(linkedRoom.Id, _clock);
            }
        }
    }

    private async Task ShowRoomAsync(ISession session)
    {
        var playerId = session.PlayerId;
        var fmt = session.Formatter;

        if (playerId is null)
        {
            await session.WriteLineAsync(fmt.FormatError("You are nowhere."));
            return;
        }

        var roomId = _state.Containers.GetContainer(playerId);
        if (roomId is null)
        {
            await session.WriteLineAsync(fmt.FormatError("You are nowhere."));
            return;
        }

        var room = _state.Objects!.Get<IRoom>(roomId);
        if (room is null)
        {
            await session.WriteLineAsync(fmt.FormatError("You are nowhere."));
            return;
        }

        await session.WriteLineAsync(""); // Blank line before room name
        await session.WriteLineAsync(fmt.FormatRoomName(room.Name));
        await session.WriteLineAsync(fmt.FormatRoomDescription(room.Description));

        if (room.Exits.Count > 0)
            await session.WriteLineAsync(fmt.FormatExits(room.Exits.Keys));

        // Show other players and objects in room
        var contents = _state.Containers.GetContents(roomId);
        var players = new List<string>();
        var objectNames = new List<string>();

        foreach (var objId in contents)
        {
            if (objId == playerId) continue; // Skip self

            var obj = _state.Objects.Get<IMudObject>(objId);
            if (obj is IPlayer)
            {
                // It's another player - find their name
                var otherSession = _state.Sessions.GetByPlayerId(objId);
                players.Add(otherSession?.PlayerName ?? obj.Name);
            }
            else if (obj is IItem item)
            {
                objectNames.Add(item.ShortDescription);
            }
            else if (obj is ILiving living)
            {
                // Non-player living: show short room-facing description ("a shopkeeper")
                objectNames.Add(living.ShortDescription);
            }
            else if (obj is not null)
            {
                objectNames.Add(obj.Name);
            }
        }

        if (players.Count > 0)
            await session.WriteLineAsync(fmt.FormatPlayersHere(players));

        if (objectNames.Count > 0)
        {
            var formatted = ItemFormatter.FormatGroupedList(objectNames);
            await session.WriteLineAsync(fmt.FormatObjectsHere(formatted));
        }
    }
}
