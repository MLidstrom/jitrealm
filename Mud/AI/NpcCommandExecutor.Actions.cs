using System.Text.RegularExpressions;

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

        // Track this speech in the in-memory buffer
        _state.NpcRecentActions.TrackSpeech(npcId, message);

        _state.Messages.Enqueue(new MudMessage(npcId, null, MessageType.Say, message, roomId));
        _state.EventLog.Record(roomId, Grammar.Capitalize($"{npcName} said: {message}"));

        // Store dialog memory so NPC remembers what it said (to avoid repetition)
        StoreDialogMemory(npcId, message, roomId);

        // Trigger room event for other NPCs
        _ = TriggerRoomEventAsync(new RoomEvent
        {
            Type = RoomEventType.Speech,
            ActorId = npcId,
            ActorName = npcName,
            Message = message
        }, roomId);

        return true;
    }

    private static string TruncateForLog(string text, int maxLen)
    {
        return text.Length <= maxLen ? text : text[..maxLen] + "...";
    }

    /// <summary>
    /// Store a memory of what the NPC said for dialog continuity.
    /// Uses the npc_memories table with Kind = "own_dialog".
    /// </summary>
    private void StoreDialogMemory(string npcId, string message, string roomId)
    {
        var memorySystem = _state.MemorySystem;
        if (memorySystem is null)
            return;

        // Determine who the NPC is talking to
        string? subjectPlayer = null;
        if (_currentInteractorId is not null)
        {
            var session = _state.Sessions.GetByPlayerId(_currentInteractorId);
            subjectPlayer = session?.PlayerName;
        }

        // Bound message length
        var boundedMessage = message.Length > 300 ? message[..300] + "..." : message;

        var content = subjectPlayer is not null
            ? $"I said to {subjectPlayer}: \"{boundedMessage}\""
            : $"I said: \"{boundedMessage}\"";

        var memoryWrite = new NpcMemoryWrite(
            Id: Guid.NewGuid(),
            NpcId: npcId,
            SubjectPlayer: subjectPlayer,
            RoomId: roomId,
            AreaId: null,
            Kind: "own_dialog",
            Importance: 40, // Slightly higher than incoming conversation (30)
            Tags: new[] { "dialog", $"room:{roomId}" },
            Content: content,
            ExpiresAt: memorySystem.Retention.ExpiresAt("own_dialog", DateTimeOffset.UtcNow),
            Embedding: null);

        memorySystem.TryEnqueueMemoryWrite(memoryWrite);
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

        // Track this emote in the in-memory buffer
        _state.NpcRecentActions.TrackEmote(npcId, action);

        _state.Messages.Enqueue(new MudMessage(npcId, null, MessageType.Emote, action, roomId));
        _state.EventLog.Record(roomId, Grammar.Capitalize($"{npcName} {action}"));

        // Trigger room event for other NPCs
        _ = TriggerRoomEventAsync(new RoomEvent
        {
            Type = RoomEventType.Emote,
            ActorId = npcId,
            ActorName = npcName,
            Message = action
        }, roomId);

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
        MoveAndAnnounce(npcId, npcName, direction, roomId, destinationId);
        return true;
    }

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

    private void MoveAndAnnounce(string npcId, string npcName, string direction, string fromId, string toId)
    {
        _ = TriggerRoomEventAsync(new RoomEvent
        {
            Type = RoomEventType.Departure,
            ActorId = npcId,
            ActorName = npcName,
            Direction = direction
        }, fromId);
        _state.Messages.Enqueue(new MudMessage(npcId, null, MessageType.Emote, $"leaves {direction}.", fromId));

        _state.Containers.Move(npcId, toId);

        var oppositeDir = GetOppositeDirection(direction);
        _ = TriggerRoomEventAsync(new RoomEvent
        {
            Type = RoomEventType.Arrival,
            ActorId = npcId,
            ActorName = npcName,
            Direction = oppositeDir
        }, toId);

        var arrivalMsg = oppositeDir is not null ? $"arrives from the {oppositeDir}." : "arrives.";
        _state.Messages.Enqueue(new MudMessage(npcId, null, MessageType.Emote, arrivalMsg, toId));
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

            if (obj is ILiving living && obj.Name.ToLowerInvariant().Contains(targetName))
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

        // Record event
        _state.EventLog.Record(roomId, Grammar.Capitalize($"{npcName} attacks {targetDisplayName}!"));

        // Trigger room event
        _ = TriggerRoomEventAsync(new RoomEvent
        {
            Type = RoomEventType.Combat,
            ActorId = npcId,
            ActorName = npcName,
            Target = targetDisplayName,
            TargetId = targetId
        }, roomId);

        return true;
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
            _state.Messages.Enqueue(new MudMessage(npcId, null, MessageType.Emote, "tries to flee but fails!", roomId));
            return true;
        }

        // Pick random exit
        var exit = exits[Random.Shared.Next(exits.Count)];

        // End combat
        _state.Combat.EndCombat(npcId);

        // Announce flee
        _state.Messages.Enqueue(new MudMessage(npcId, null, MessageType.Emote, $"flees {exit.Key}!", roomId));

        // Move NPC
        _state.Containers.Move(npcId, exit.Value);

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
