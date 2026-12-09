using System.Text.RegularExpressions;

namespace JitRealm.Mud.AI;

/// <summary>
/// Executes commands on behalf of NPCs. NPCs can issue player-like commands
/// such as "say", "emote", "go", "get", "drop", "kill", "flee".
/// </summary>
public sealed partial class NpcCommandExecutor
{
    private readonly WorldState _state;
    private readonly IClock _clock;

    // Track the current interactor during command execution (who the NPC is responding to)
    private string? _currentInteractorId;

    // Track the last failure reason for command feedback
    private string? _lastFailureReason;

    // Set when speech or an emote is dropped as a repetition
    private bool _suppressedAsRepeat;

    // State key for storing last command results
    private const string LastCommandResultsKey = "_npc_last_cmd_results";

    // Regex to match *emote* or [emote] patterns (LLMs use both)
    private static readonly Regex EmotePattern = new(@"(\*([^*]+)\*|\[([^\]]+)\])", RegexOptions.Compiled);

    // Regex to detect and fix first-person emotes (I smile → smiles)
    private static readonly Regex FirstPersonPattern = new(@"^I\s+(\w+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Regex to match command markup: [cmd:command args] or {cmd:command args}
    private static readonly Regex CommandMarkupPattern = new(@"[\[{]cmd:([^\]}]+)[\]}]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Regex to match goal markup: [goal:type] or goal:type (brackets optional)
    // Also supports [goal:type target]
    private static readonly Regex GoalMarkupPattern = new(@"(?:[\[{])?goal:([^\]}\r\n]+)(?:[\]}])?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Regex to match goal clear: [goal:clear], [goal:done], goal:clear, etc. (brackets optional)
    // Captures the full content after goal: for patterns starting with clear/done/complete/none
    private static readonly Regex GoalClearPattern = new(@"(?:[\[{])?goal:((?:clear|done|complete|none)(?:\s+[^\]}\r\n]*)?)(?:[\]}])?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Regex to match plan markup: [plan:step1|step2|step3] or plan:step1|step2|step3 (brackets optional)
    // Also supports [plan:goalType:step1|step2|step3]
    // Captures full content after "plan:" for further parsing
    private static readonly Regex PlanMarkupPattern = new(@"(?:[\[{])?plan:([^\]}\r\n]+)(?:[\]}])?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // A goal type is a word such as "sell_items"
    private static readonly Regex GoalTypePattern = new(@"^\p{L}[\p{L}\p{N}_-]*$", RegexOptions.Compiled);

    // Plan steps copied from the examples in the prompt: "step1", "step 2", "<next step>", "..."
    private static readonly Regex PlaceholderStepPattern = new(@"^(step[ _]?\d+|<.*>|\.+)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Regex to match step actions: [step:done], [step:skip], step:done, step:skip (brackets optional)
    // Also supports [step:goalType:done], [step:goalType:skip]
    // Captures full content after "step:" for further parsing
    private static readonly Regex StepActionPattern = new(@"(?:[\[{])?step:([^\]}\r\n]+)(?:[\]}])?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Commands that NPCs are forbidden from using via [cmd:...] markup
    private static readonly HashSet<string> ForbiddenCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "quit", "logout", "exit", "password", "save", "delete", "suicide",
        "patch", "stat", "destruct", "reset", "goto", "pwd", "ls", "cd", "cat", "more", "edit", "ledit", "perf"
    };

    public NpcCommandExecutor(WorldState state, IClock clock)
    {
        _state = state;
        _clock = clock;
    }

    /// <summary>
    /// Execute a command on behalf of an NPC.
    /// </summary>
    /// <param name="npcId">The ID of the NPC executing the command.</param>
    /// <param name="command">The command string (e.g., "emote looks around", "say Hello!").</param>
    /// <returns>True if the command was executed, false if unrecognized or failed.</returns>
    public async Task<bool> ExecuteAsync(string npcId, string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return false;

        var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return false;

        var cmd = parts[0].ToLowerInvariant();
        var args = parts.Skip(1).ToArray();

        // Get NPC info
        var npc = _state.Objects?.Get<IMudObject>(npcId);
        if (npc is null)
            return false;

        var roomId = _state.Containers.GetContainer(npcId);
        if (roomId is null)
            return false;

        // Check capabilities if NPC implements ILlmNpc
        var capabilities = (npc is ILlmNpc llmNpc)
            ? llmNpc.Capabilities
            : NpcCapabilities.Humanoid;

        // Clear failure reason before execution
        _lastFailureReason = null;
        _suppressedAsRepeat = false;

        var result = await DispatchAsync(npcId, npc.Name, roomId, cmd, args, capabilities);

        // A dropped repetition is not a failed action; counting it would trigger re-planning
        if (_suppressedAsRepeat)
            return false;

        // Log command execution
        _state.LlmDebugger?.LogCommand(npcId, command, result);

        // Record result for feedback to NPC on next turn (include failure reason if any)
        RecordCommandResult(npcId, cmd, args, result, _lastFailureReason);

        if (result)
            RecordWorkingMemory(npcId, command, roomId);

        return result;
    }

    private async Task<bool> DispatchAsync(
        string npcId, string npcName, string roomId, string cmd, string[] args, NpcCapabilities capabilities)
    {
        return cmd switch
        {
            // Communication
            "say" => ExecuteSay(npcId, npcName, roomId, args, capabilities),
            "emote" or "me" => ExecuteEmote(npcId, npcName, roomId, args, capabilities),

            // Movement
            "go" => await ExecuteGoAsync(npcId, npcName, roomId, args, capabilities),
            "n" or "north" => await ExecuteGoAsync(npcId, npcName, roomId, new[] { "north" }, capabilities),
            "s" or "south" => await ExecuteGoAsync(npcId, npcName, roomId, new[] { "south" }, capabilities),
            "e" or "east" => await ExecuteGoAsync(npcId, npcName, roomId, new[] { "east" }, capabilities),
            "w" or "west" => await ExecuteGoAsync(npcId, npcName, roomId, new[] { "west" }, capabilities),
            "u" or "up" => await ExecuteGoAsync(npcId, npcName, roomId, new[] { "up" }, capabilities),
            "d" or "down" => await ExecuteGoAsync(npcId, npcName, roomId, new[] { "down" }, capabilities),

            // Item manipulation
            "get" or "take" => await ExecuteGetAsync(npcId, npcName, roomId, args, capabilities),
            "drop" => await ExecuteDropAsync(npcId, npcName, roomId, args, capabilities),
            "give" => await ExecuteGiveAsync(npcId, npcName, roomId, args, capabilities),

            // Equipment
            "equip" or "wear" or "wield" => ExecuteEquip(npcId, npcName, roomId, args, capabilities),
            "unequip" or "remove" => ExecuteUnequip(npcId, npcName, roomId, args, capabilities),

            // Combat
            "kill" or "attack" => ExecuteAttack(npcId, npcName, roomId, args, capabilities),
            "flee" or "retreat" => ExecuteFlee(npcId, npcName, roomId, capabilities),

            // Items
            "use" or "drink" or "eat" => ExecuteUse(npcId, npcName, roomId, args, capabilities),

            // Any other command - try as a local room command (well, shop, etc.)
            _ => await ExecuteLocalCommandAsync(npcId, npcName, roomId, cmd, args, capabilities)
        };
    }

    // Record successful actions into working memory
    private void RecordWorkingMemory(string npcId, string command, string roomId)
    {
        _state.MemorySystem?.TryEnqueueWorkingMemory(new NpcWorkingMemoryEntry(
            NpcId: npcId,
            EventType: "action",
            Content: command,
            ActorName: null,
            RoomId: roomId,
            CreatedAt: DateTimeOffset.UtcNow,
            ExpiresAt: DateTimeOffset.UtcNow.AddMinutes(10)));
    }

    /// <summary>
    /// Sets a failure reason for command feedback.
    /// </summary>
    private bool Fail(string reason)
    {
        _lastFailureReason = reason;
        return false;
    }

    /// <summary>
    /// Records a command result in the NPC's state for feedback on the next LLM call.
    /// </summary>
    private void RecordCommandResult(string npcId, string cmd, string[] args, bool success, string? reason = null)
    {
        var stateStore = _state.Objects?.GetStateStore(npcId);
        if (stateStore is null)
            return;

        // Build result description
        var argStr = args.Length > 0 ? string.Join(" ", args) : "";
        string resultStr;
        if (success)
        {
            resultStr = $"[OK] {cmd} {argStr}".Trim();
        }
        else
        {
            resultStr = reason is not null
                ? $"[FAILED] {cmd} {argStr} - {reason}".Trim()
                : $"[FAILED] {cmd} {argStr}".Trim();
        }

        // Get existing results and add new one
        var results = stateStore.Get<List<string>>(LastCommandResultsKey) ?? new List<string>();
        results.Add(resultStr);

        // Keep only last 3 results to avoid bloat
        if (results.Count > 3)
            results = results.Skip(results.Count - 3).ToList();

        stateStore.Set(LastCommandResultsKey, results);
    }

    /// <summary>
    /// Gets and clears the last command results for an NPC.
    /// Called by BuildNpcContextAsync to include feedback in the next prompt.
    /// </summary>
    public static List<string> GetAndClearCommandResults(IStateStore? stateStore)
    {
        if (stateStore is null)
            return new List<string>();

        var results = stateStore.Get<List<string>>(LastCommandResultsKey) ?? new List<string>();
        if (results.Count > 0)
        {
            // Clear after reading so each result is only shown once
            stateStore.Remove(LastCommandResultsKey);
        }
        return results;
    }

    /// <summary>
    /// Peeks at the last command results without clearing them.
    /// Used for building memory queries before full context retrieval.
    /// </summary>
    public static List<string> PeekCommandResults(IReadOnlyStateStore? stateStore)
    {
        if (stateStore is null)
            return new List<string>();

        return stateStore.Get<List<string>>(LastCommandResultsKey) ?? new List<string>();
    }

    /// <summary>
    /// Counts the number of consecutive failures from the end of the results list.
    /// Used for "blocked detection" - if too many failures, NPC should re-plan.
    /// </summary>
    public static int CountConsecutiveFailures(IReadOnlyList<string> results)
    {
        int count = 0;
        // Count from end backwards
        for (int i = results.Count - 1; i >= 0; i--)
        {
            if (results[i].StartsWith("[FAILED]", StringComparison.OrdinalIgnoreCase))
                count++;
            else
                break; // Stop at first success
        }
        return count;
    }

    /// <summary>
    /// Extracts a summary of failed commands for memory query context.
    /// Returns something like "Failed: go north, get water"
    /// </summary>
    public static string? BuildFailureSummary(IReadOnlyList<string> results)
    {
        var failures = results
            .Where(r => r.StartsWith("[FAILED]", StringComparison.OrdinalIgnoreCase))
            .Select(r => r.Replace("[FAILED]", "").Trim())
            .ToList();

        if (failures.Count == 0)
            return null;

        return $"Failed actions: {string.Join("; ", failures)}";
    }

    private string? FindLivingInRoom(string name, string roomId, string excludeId)
    {
        var found = LivingFinder.InRoom(_state, roomId, name, excludeId);
        if (found is not null)
            return found;

        // LLM output like "give sword to player" means whoever the NPC is responding to
        if (name == "player" && _currentInteractorId is not null &&
            _state.Containers.GetContents(roomId).Contains(_currentInteractorId))
        {
            return _currentInteractorId;
        }

        return null;
    }

    private string? FindItemInContainer(string name, string containerId)
    {
        // LLM output often includes an article, e.g. "drop the pie"
        foreach (var article in new[] { "a ", "an ", "the " })
        {
            if (name.StartsWith(article, StringComparison.OrdinalIgnoreCase))
            {
                name = name[article.Length..];
                break;
            }
        }

        // Same ranked matching as player commands, so "silver coins" does not match a gold pile
        return _state.CreateContext(containerId, _clock).FindItem(name, containerId);
    }

    private async Task TriggerRoomEventAsync(RoomEvent roomEvent, string roomId)
    {
        if (_state.Objects is null) return;

        var contents = _state.Containers.GetContents(roomId);
        foreach (var objId in contents)
        {
            if (objId == roomEvent.ActorId) continue;

            var obj = _state.Objects.Get<IMudObject>(objId);
            if (obj is ILlmNpc llmNpc)
            {
                var ctx = _state.CreateContext(objId, _clock);
                await llmNpc.OnRoomEventAsync(roomEvent, ctx);
            }
        }
    }

    /// <summary>
    /// Execute a local room command (like "draw" for well).
    /// </summary>
    private async Task<bool> ExecuteLocalCommandAsync(string npcId, string npcName, string roomId, string cmd, string[] args, NpcCapabilities capabilities)
    {
        if (!capabilities.HasFlag(NpcCapabilities.CanManipulateItems))
            return Fail("cannot manipulate items");

        // Get the room
        var room = _state.Objects?.Get<IRoom>(roomId);
        if (room is null)
            return Fail("not in a room");

        // Check if room has local commands
        if (room is not IHasCommands roomWithCommands)
            return Fail($"'{cmd}' not available here");

        // Find the matching command
        var localCmd = roomWithCommands.LocalCommands
            .FirstOrDefault(c => c.Name.Equals(cmd, StringComparison.OrdinalIgnoreCase) ||
                                  c.Aliases.Any(a => a.Equals(cmd, StringComparison.OrdinalIgnoreCase)));

        if (localCmd is null)
            return Fail($"'{cmd}' not available here");

        // Create context and execute
        try
        {
            var ctx = new MudContext(_state, _clock, _state.LlmService)
            {
                State = _state.Objects!.GetStateStore(roomId) ?? new DictionaryStateStore(),
                CurrentObjectId = roomId,
                RoomId = roomId
            };

            await roomWithCommands.HandleLocalCommandAsync(localCmd.Name, args, npcId, ctx);

            // Record the action
            _state.EventLog.Record(roomId, $"{npcName} uses the {localCmd.Name}.");

            return true;
        }
        catch (Exception ex)
        {
            _state.LlmDebugger?.Log($"LOCAL_CMD_FAIL: {npcId} - {cmd}: {ex.Message}");
            return Fail($"'{cmd}' failed");
        }
    }
}
