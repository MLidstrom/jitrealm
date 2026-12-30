using System.Text.RegularExpressions;
using JitRealm.Mud.Social;

namespace JitRealm.Mud.AI;

/// <summary>Speech, emotes, movement and combat.</summary>
public sealed partial class NpcCommandExecutor
{
    private bool ExecuteSay(string npcId, string npcName, string roomId, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanSpeak))
            return false;

        if (args.Length == 0)
            return false;

        var message = string.Join(" ", args);

        // Check for repetition - reject if too similar to recent speech
        if (_state.NpcRecentActions.IsSpeechTooSimilar(npcId, message))
        {
            _state.LlmDebugger?.Log($"BLOCKED_REPEAT: {npcId} - \"{TruncateForLog(message, 50)}\"");
            _suppressedAsRepeat = true;
            return false; // Silently reject the repetition
        }

        TurnToInteractor(npcId);
        _state.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Speech,
            RoomId = roomId,
            Heard = new RoomEvent { Type = RoomEventType.Speech, ActorId = npcId, ActorName = npcName, Message = message },
            Template = "$N $vsay: $s",
            ActorId = npcId,
            Text = message
        });

        return true;
    }

    // An NPC faces the one it answers
    private void TurnToInteractor(string npcId)
    {
        if (_currentInteractorId is { } other && other != npcId)
            Turning.Toward(_state, npcId, other);
    }

    private static string TruncateForLog(string text, int maxLen)
    {
        return text.Length <= maxLen ? text : text[..maxLen] + "...";
    }

    private bool ExecuteEmote(string npcId, string npcName, string roomId, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanEmote))
            return false;

        if (args.Length == 0)
            return false;

        var action = FixFirstPersonEmote(string.Join(" ", args));

        // Check for repetition - reject if too similar to recent emotes
        if (_state.NpcRecentActions.IsEmoteTooSimilar(npcId, action))
        {
            _state.LlmDebugger?.Log($"BLOCKED_EMOTE_REPEAT: {npcId} - \"{TruncateForLog(action, 40)}\"");
            _suppressedAsRepeat = true;
            return false; // Silently reject the repetition
        }

        TurnToInteractor(npcId);
        Commands.Social.Mentions.Publish(_state, roomId, npcId, "$s", action, ownTemplate: "$N $vemote: $s",
            heard: new RoomEvent { Type = RoomEventType.Emote, ActorId = npcId, ActorName = npcName, Message = action });

        return true;
    }

    private async Task<bool> ExecuteGoAsync(string npcId, string npcName, string roomId, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanWander))
            return GoFail(npcId, "no CanWander capability", "cannot move");

        if (args.Length == 0)
            return GoFail(npcId, "no direction specified", "no direction specified");

        var direction = args[0].ToLowerInvariant();

        var room = _state.Objects?.Get<IRoom>(roomId);
        if (room is null)
            return GoFail(npcId, $"room '{roomId}' not found", "room not found");

        // Find matching exit
        var exitKey = room.Exits.Keys.FirstOrDefault(k =>
            k.Equals(direction, StringComparison.OrdinalIgnoreCase));

        if (exitKey is null)
        {
            var availableExits = string.Join(", ", room.Exits.Keys.Where(e => !room.HiddenExits.Contains(e)));
            return GoFail(npcId, $"no exit '{direction}' in room (available: {availableExits})",
                $"no exit '{direction}' (valid: {availableExits})");
        }

        var destinationId = room.Exits[exitKey];

        // Load destination room if not already loaded
        var destRoom = _state.Objects!.Get<IRoom>(destinationId)
            ?? await _state.Objects.LoadAsync<IRoom>(destinationId, _state);
        if (destRoom is null)
            return GoFail(npcId, $"destination '{destinationId}' failed to load", "destination blocked");

        await ActivateRoomAsync(destRoom);
        MoveAndAnnounce(npcId, npcName, direction, room, destinationId);
        return true;
    }

    private bool ExecuteSit(string npcId, string[] args, NpcCapabilities capabilities)
    {
        // A cat has no use for chairs
        if (!capabilities.HasFlag(NpcCapabilities.CanManipulateItems))
            return Fail("cannot sit on furniture");
        if (Sitting.On(_state, npcId, string.Join(" ", args)) is { } refusal)
            return Fail(refusal);
        RememberSatOrStood(npcId);
        return true;
    }

    private bool ExecuteStand(string npcId)
    {
        if (!Sitting.StandUp(_state, npcId))
            return Fail("already standing");
        RememberSatOrStood(npcId);
        return true;
    }

    /// <summary>How long an NPC that sat down or stood up stays so, unless it answers someone or leaves the room.</summary>
    public static readonly TimeSpan SettledTime = TimeSpan.FromMinutes(5);

    // Where and when each NPC last sat down or stood up
    private readonly Dictionary<string, (string RoomId, DateTimeOffset At)> _satOrStood = new(StringComparer.OrdinalIgnoreCase);

    private void RememberSatOrStood(string npcId)
    {
        if (_state.Containers.GetContainer(npcId) is { } roomId)
            _satOrStood[npcId] = (roomId, _clock.Now);
    }

    /// <summary>
    /// Whether an NPC sat down or stood up in this room a short while ago. Left to itself the model is asked for
    /// one step after another, and with nothing else to do it would sit and stand by turns.
    /// </summary>
    public bool HasJustSatOrStood(string npcId) =>
        _satOrStood.TryGetValue(npcId, out var last)
        && last.RoomId == _state.Containers.GetContainer(npcId)
        && _clock.Now - last.At < SettledTime;

    private bool GoFail(string npcId, string logMessage, string reason)
    {
        _state.LlmDebugger?.Log($"GO_FAIL: {npcId} - {logMessage}");
        return Fail(reason);
    }

    // NPCs activate rooms like players do. Safe: ProcessSpawnsAsync checks for existing instances globally.
    private async Task ActivateRoomAsync(IRoom room)
    {
        _ = _state.ProcessSpawnsAsync(room.Id, _clock);

        // Linked rooms (e.g., shop storage)
        if (room is not IHasLinkedRooms hasLinkedRooms)
            return;

        foreach (var linkedRoomId in hasLinkedRooms.LinkedRooms)
        {
            var linkedRoom = await _state.Objects!.LoadAsync<IRoom>(linkedRoomId, _state);
            if (linkedRoom is not null)
                _ = _state.ProcessSpawnsAsync(linkedRoom.Id, _clock);
        }
    }

    private void MoveAndAnnounce(string npcId, string npcName, string direction, IRoom from, string toId)
    {
        Sitting.StandUp(_state, npcId);
        var shown = MovementLines.Visible(from, direction);
        var cameFrom = shown is null ? null : GetOppositeDirection(shown);
        MovementLines.Leave(_state, npcId, from.Id, MovementLines.Leaving(shown), shown,
            heard: new RoomEvent { Type = RoomEventType.Departure, ActorId = npcId, ActorName = npcName, Direction = shown });

        _state.Containers.Move(npcId, toId);
        MovementLines.Arrive(_state, npcId, toId, $"$N $varrive{MovementLines.ComingFrom(cameFrom)}.",
            heard: new RoomEvent { Type = RoomEventType.Arrival, ActorId = npcId, ActorName = npcName, Direction = cameFrom });
    }

    private bool ExecuteAttack(string npcId, string npcName, string roomId, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanAttack))
            return Fail("cannot attack");

        if (args.Length == 0)
            return Fail("no target specified");

        var targetName = string.Join(" ", args).ToLowerInvariant();

        // Find target in room
        var contents = _state.Containers.GetContents(roomId);
        string? targetId = null;
        string? targetDisplayName = null;

        foreach (var objId in contents)
        {
            if (objId == npcId) continue;

            var obj = _state.Objects?.Get<IMudObject>(objId);
            if (obj is null) continue;

            // The whole name or alias: part of a name must not point the attack at someone else
            if (obj is ILiving living && IsCalled(living, targetName))
            {
                targetId = objId;
                targetDisplayName = obj.Name;
                break;
            }
        }

        if (targetId is null)
            return Fail($"'{targetName}' not found in room");

        if (CombatRules.RefusalReason(_state, npcId, targetId) is { } refusal)
            return Fail(refusal);

        // Start combat
        _state.Combat.StartCombat(npcId, targetId, _clock.Now);
        CombatLines.Attack(_state, npcId, targetId, roomId,
            new RoomEvent { Type = RoomEventType.Combat, ActorId = npcId, ActorName = npcName, Target = targetDisplayName, TargetId = targetId });

        return true;
    }

    private static bool IsCalled(ILiving living, string name)
    {
        var bare = name.StartsWith("the ", StringComparison.Ordinal) ? name[4..]
            : name.StartsWith("an ", StringComparison.Ordinal) ? name[3..]
            : name.StartsWith("a ", StringComparison.Ordinal) ? name[2..]
            : name;

        return living.Aliases.Prepend(living.Name)
            .Any(n => n.Equals(name, StringComparison.OrdinalIgnoreCase) || n.Equals(bare, StringComparison.OrdinalIgnoreCase));
    }

    private bool ExecuteFlee(string npcId, string npcName, string roomId, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanFlee))
            return false;

        // Check if in combat
        if (!_state.Combat.IsInCombat(npcId))
            return false;

        // Get room exits
        var room = _state.Objects?.Get<IRoom>(roomId);
        if (room is null)
            return false;

        // A hidden exit is no way out of a fight
        var exits = room.Exits.Where(e => !room.HiddenExits.Contains(e.Key)).ToList();
        if (exits.Count == 0)
            return false;

        // Random flee chance (50%)
        if (Random.Shared.Next(100) >= 50)
        {
            // Flee failed
            _state.Notifier.Publish(new Happening
            {
                Kind = HappeningKind.Movement,
                RoomId = roomId,
                Template = "$N $vtry to flee but $vfail!",
                ActorId = npcId
            });
            return true;
        }

        // Pick random exit
        var exit = exits[Random.Shared.Next(exits.Count)];

        // End combat
        _state.Combat.EndCombat(npcId);

        MovementLines.Leave(_state, npcId, roomId, "$N $vflee $o!", exit.Key);
        _state.Containers.Move(npcId, exit.Value);
        var cameFrom = GetOppositeDirection(exit.Key);
        MovementLines.Arrive(_state, npcId, exit.Value, $"$N $varrive{MovementLines.ComingFrom(cameFrom)}.");

        return true;
    }

    private static string? GetOppositeDirection(string direction)
    {
        return direction.ToLowerInvariant() switch
        {
            "north" or "n" => "south",
            "south" or "s" => "north",
            "east" or "e" => "west",
            "west" or "w" => "east",
            "up" or "u" => "below",
            "down" or "d" => "above",
            "northeast" or "ne" => "southwest",
            "northwest" or "nw" => "southeast",
            "southeast" or "se" => "northwest",
            "southwest" or "sw" => "northeast",
            _ => null
        };
    }
}
