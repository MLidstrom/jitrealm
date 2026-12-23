using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Players;
using JitRealm.Mud.Social;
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

            // What is typed faster than this waits its turn. The web client has its own limit.
            if (session is TelnetSession telnet && telnet.HasPendingInput && !MayRunCommand(telnet))
                continue;

            try
            {
                var input = await session.ReadLineAsync();
                if (input is null) continue;

                // Any line shows the player is there, an empty one too (and so does a password)
                if (session.PlayerId is { } activeId)
                {
                    _state.Activity.Touch(activeId, _clock.Now);

                    // Enter brings back one who was marked away for lack of input, but not one who typed afk
                    if (string.IsNullOrWhiteSpace(input)
                        && AwayStatus.IsAutomatic(_state.CreateContext(activeId).State)
                        && AwayStatus.Clear(_state.CreateContext(activeId).State))
                        await session.WriteLineAsync("You are no longer away.");
                }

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

                await EchoInputAsync(session, input.Trim());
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

    private const double CommandsPerSecond = 5;
    private const double CommandBurst = 20;

    private sealed class Allowance
    {
        public double Commands = CommandBurst;
        public long RefilledAt = Environment.TickCount64;
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<ISession, Allowance> _allowances = new();

    private bool MayRunCommand(ISession session)
    {
        var allowance = _allowances.GetValue(session, _ => new Allowance());
        var now = Environment.TickCount64;
        allowance.Commands = Math.Min(CommandBurst, allowance.Commands + (now - allowance.RefilledAt) / 1000.0 * CommandsPerSecond);
        allowance.RefilledAt = now;
        if (allowance.Commands < 1)
            return false;

        allowance.Commands--;
        return true;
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

    /// <summary>
    /// With a split screen the typed line stays on the input row and is gone once it is sent. Put it
    /// in the output as "> text", so the answers are told apart from the long text around them.
    /// </summary>
    private static Task EchoInputAsync(ISession session, string input)
    {
        if (session.TerminalUI?.SupportsSplitScreen != true)
            return Task.CompletedTask;

        var text = new string(input.Where(c => !char.IsControl(c)).ToArray());
        return session.WriteLineAsync(session.Formatter.FormatInfo("> " + text));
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

        // The player's own short words are put out before the line is read
        var expanded = PlayerAliases.Expand(input, _state.CreateContext(playerId).State, _commandRegistry);
        if (!ReferenceEquals(expanded, input))
        {
            input = expanded;
            parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            cmd = parts[0].ToLowerInvariant();
        }

        // Anything but afk itself (and leaving) brings the player back
        if (cmd is not ("afk" or "quit" or "exit" or "q")
            && AwayStatus.Clear(_state.CreateContext(playerId).State))
            await session.WriteLineAsync("You are no longer away.");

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
                await session.WriteLineAsync(LocalCommandDispatcher.UnknownCommandMessage(cmd));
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

    /// <summary>The room as the player sees it on entering the game: the same text as <c>look</c>, without telling the room.</summary>
    private async Task ShowRoomAsync(ISession session)
    {
        if (session.PlayerId is null || _state.Containers.GetContainer(session.PlayerId) is null)
        {
            await session.WriteLineAsync(session.Formatter.FormatError("You are nowhere."));
            return;
        }

        await _commandDispatcher.TryExecuteAsync(session, "look", Array.Empty<string>(), announce: false);
    }
}
