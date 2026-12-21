using JitRealm.Mud.AI;
using JitRealm.Mud.Social;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;
using JitRealm.Mud.Security;

namespace JitRealm.Mud;

/// <summary>
/// Finds and executes local commands from rooms and items.
/// Local commands are context-sensitive commands provided by objects
/// the player is currently interacting with.
/// </summary>
public class LocalCommandDispatcher
{
    private readonly WorldState _state;
    private readonly TimeSpan _timeout;

    public LocalCommandDispatcher(WorldState state, TimeSpan? timeout = null)
    {
        _state = state;
        _timeout = timeout ?? SafeInvoker.Policy.HookTimeout;
    }

    /// <summary>
    /// Doing one's post at the counter is turning to the postmaster: only they perceive it (it says
    /// nothing to anyone else, as mail is private), so that they take note of the customer.
    /// </summary>
    private void TurnToPostmaster(string roomId, string playerId)
    {
        var contents = _state.Containers.GetContents(roomId).ToList();
        var postmaster = contents.FirstOrDefault(id => id.StartsWith("npcs/postmaster.cs#", StringComparison.OrdinalIgnoreCase));
        if (postmaster is null)
            return;

        _state.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Action,
            RoomId = roomId,
            Template = "",
            ActorId = playerId,
            TargetId = postmaster,
            Unseen = contents.Where(id => id != postmaster).ToList()
        });
    }

    /// <summary>
    /// Try to find and execute a local command.
    /// Checks room, inventory items, and equipped items in order.
    /// </summary>
    /// <param name="playerId">The player executing the command</param>
    /// <param name="command">The command name (lowercase)</param>
    /// <param name="args">Arguments passed to the command</param>
    /// <param name="createContext">Factory to create IMudContext for an object</param>
    /// <returns>True if command was found and executed</returns>
    public async Task<bool> TryExecuteAsync(
        string playerId,
        string command,
        string[] args,
        Func<string, IMudContext> createContext)
    {
        // Someone asleep can do none of them (and nothing else that is not a command)
        if (Posture.PostureOf(_state, playerId) == BodyPosture.Asleep
            && _state.Sessions.GetByPlayerId(playerId)?.IsWizard != true)
        {
            createContext(playerId).Notify(playerId, Posture.Refusal(BodyPosture.Asleep, PostureNeeds.Awake)!);
            return true;
        }

        // Check room first
        var roomId = _state.Containers.GetContainer(playerId);
        if (roomId != null)
        {
            var room = _state.Objects?.Get<IRoom>(roomId);
            if (room is IHasCommands roomWithCommands)
            {
                var match = FindCommand(roomWithCommands.LocalCommands, command);
                if (match != null)
                {
                    var ctx = createContext(roomId);
                    await ExecuteWithTimeoutAsync(roomWithCommands, match.Name, args, playerId, ctx);
                    return true;
                }
            }

            // A hall of fame board is read with fame
            if (room is IHallOfFame && MatchesCommand(HallOfFame.Command, command))
            {
                var ctx = createContext(roomId);
                if (_state.Fame is { } fame) await fame.RunAsync(text => ctx.Notify(playerId, text));
                else ctx.Notify(playerId, "The board is blank here.");
                return true;
            }

            // A post office handles the mail commands itself
            if (room is IPostOffice && MatchesCommand(MailActions.Command, command))
            {
                var ctx = createContext(roomId);
                TurnToPostmaster(roomId, playerId);
                await MailActions.RunAsync(_state, playerId, args, text => ctx.Notify(playerId, text));
                return true;
            }
        }

        // Check inventory items
        var inventory = _state.Containers.GetContents(playerId);
        foreach (var itemId in inventory)
        {
            var item = _state.Objects?.Get<IItem>(itemId);
            if (item is IHasCommands itemWithCommands)
            {
                var match = FindCommand(itemWithCommands.LocalCommands, command);
                if (match != null)
                {
                    var ctx = createContext(itemId);
                    await ExecuteWithTimeoutAsync(itemWithCommands, match.Name, args, playerId, ctx);
                    return true;
                }
            }
        }

        // Check equipped items (that aren't already in inventory)
        var equipped = _state.Equipment.GetAllEquipped(playerId);
        foreach (var (slot, equippedItemId) in equipped)
        {
            if (inventory.Contains(equippedItemId)) continue; // Already checked

            var equippedItem = _state.Objects?.Get<IItem>(equippedItemId);
            if (equippedItem is IHasCommands equippedWithCommands)
            {
                var match = FindCommand(equippedWithCommands.LocalCommands, command);
                if (match != null)
                {
                    var ctx = createContext(equippedItemId);
                    await ExecuteWithTimeoutAsync(equippedWithCommands, match.Name, args, playerId, ctx);
                    return true;
                }
            }
        }

        // Last, what the player can do anywhere (the player object's own commands)
        if (_state.Objects?.Get<IMudObject>(playerId) is IHasCommands self
            && FindCommand(self.LocalCommands, command) is { } own)
        {
            await ExecuteWithTimeoutAsync(self, own.Name, args, playerId, createContext(playerId));
            return true;
        }

        return false;
    }

    /// <summary>
    /// Get all local commands currently available to a player.
    /// Used by the help command to display context-sensitive commands.
    /// </summary>
    /// <param name="playerId">The player to check commands for</param>
    /// <returns>Tuples of (source name, command info)</returns>
    public IEnumerable<(string Source, LocalCommandInfo Command)> GetAvailableCommands(string playerId)
    {
        // Room commands
        var roomId = _state.Containers.GetContainer(playerId);
        if (roomId != null)
        {
            var room = _state.Objects?.Get<IRoom>(roomId);
            if (room is IHasCommands roomWithCommands)
            {
                foreach (var cmd in roomWithCommands.LocalCommands)
                    yield return (room.Name, cmd);
            }

            if (room is IPostOffice)
                yield return (room.Name, MailActions.Command);

            if (room is IHallOfFame)
                yield return (room.Name, HallOfFame.Command);
        }

        // Inventory item commands
        var inventory = _state.Containers.GetContents(playerId);
        foreach (var itemId in inventory)
        {
            var item = _state.Objects?.Get<IItem>(itemId);
            if (item is IHasCommands itemWithCommands)
            {
                foreach (var cmd in itemWithCommands.LocalCommands)
                    yield return ($"{item.ShortDescription} (inventory)", cmd); // language-lint: ok (a label in the help list, not a sentence)
            }
        }

        // Equipped item commands
        var equippedItems = _state.Equipment.GetAllEquipped(playerId);
        foreach (var (slot, equippedItemId) in equippedItems)
        {
            if (inventory.Contains(equippedItemId)) continue;

            var equippedItem = _state.Objects?.Get<IItem>(equippedItemId);
            if (equippedItem is IHasCommands equippedWithCommands)
            {
                foreach (var localCmd in equippedWithCommands.LocalCommands)
                    yield return ($"{equippedItem.ShortDescription} (equipped)", localCmd); // language-lint: ok (a label in the help list, not a sentence)
            }
        }

        // The player's own commands
        if (_state.Objects?.Get<IMudObject>(playerId) is IHasCommands self)
        {
            foreach (var cmd in self.LocalCommands)
                yield return ("you", cmd);
        }
    }

    /// <summary>
    /// Check if a command name matches any local command (for validation).
    /// </summary>
    public bool HasCommand(string playerId, string command)
    {
        return GetAvailableCommands(playerId)
            .Any(x => MatchesCommand(x.Command, command));
    }

    /// <summary>
    /// Get help text for a specific local command.
    /// </summary>
    public string? GetCommandHelp(string playerId, string command)
    {
        var match = GetAvailableCommands(playerId)
            .FirstOrDefault(x => MatchesCommand(x.Command, command));

        if (match.Command is null)
            return null;

        var aliases = match.Command.Aliases.Count > 0
            ? $" (aliases: {string.Join(", ", match.Command.Aliases)})"
            : "";

        return $"{match.Command.Usage}{aliases}\n  {match.Command.Description}\n  Source: {match.Source}";
    }

    private LocalCommandInfo? FindCommand(IReadOnlyList<LocalCommandInfo> commands, string input)
    {
        foreach (var cmd in commands)
        {
            if (MatchesCommand(cmd, input))
                return cmd;
        }
        return null;
    }

    /// <summary>
    /// What to say when nothing handled a command: a hint for the place-bound commands (mail, fame),
    /// otherwise the usual unknown-command line.
    /// </summary>
    public static string UnknownCommandMessage(string command)
    {
        if (MatchesCommand(MailActions.Command, command))
            return "You can only use 'mail' at a post office.";
        if (MatchesCommand(HallOfFame.Command, command))
            return "You can only use 'fame' where a hall of fame board hangs, such as the inn.";
        return "Unknown command. Type 'help' for a list of commands.";
    }

    private static bool MatchesCommand(LocalCommandInfo cmd, string input)
    {
        if (cmd.Name.Equals(input, StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (var alias in cmd.Aliases)
        {
            if (alias.Equals(input, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private async Task ExecuteWithTimeoutAsync(
        IHasCommands provider,
        string command,
        string[] args,
        string playerId,
        IMudContext ctx)
    {
        try
        {
            var task = provider.HandleLocalCommandAsync(command, args, playerId, ctx);
            var completed = await Task.WhenAny(task, Task.Delay(_timeout));

            if (completed != task)
            {
                Log.For("LocalCommand").LogWarning("{Command}: timeout after {Seconds:F1}s", command, _timeout.TotalSeconds);
            }
            else if (task.IsFaulted && task.Exception is not null)
            {
                var inner = task.Exception.InnerException ?? task.Exception;
                Log.For("LocalCommand").LogError(inner, "{Command} failed", command);
            }
        }
        catch (Exception ex)
        {
            Log.For("LocalCommand").LogError(ex, "{Command} failed", command);
        }
    }
}
