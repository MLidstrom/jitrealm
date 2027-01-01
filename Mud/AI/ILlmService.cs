namespace JitRealm.Mud.AI;

/// <summary>
/// Which LLM "profile" to use for a completion.
/// NPC should use a fast/cheap model; Story can use a larger, slower model.
/// </summary>
public enum LlmProfile
{
    Npc,
    Story,

    /// <summary>The story model, told to keep to the facts. Does not wait in line with NPC replies.</summary>
    Summary
}

/// <summary>
/// Service interface for LLM completions.
/// </summary>
public interface ILlmService
{
    /// <summary>
    /// Whether the LLM service is enabled and available.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Generate a completion from the LLM.
    /// </summary>
    /// <param name="systemPrompt">The system prompt defining behavior.</param>
    /// <param name="userMessage">The user/player message to respond to.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The LLM's response text, or null if disabled/failed.</returns>
    Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default);

    /// <summary>
    /// Generate a completion from the LLM using a specific model profile.
    /// </summary>
    Task<string?> CompleteAsync(
        string systemPrompt,
        string userMessage,
        LlmProfile profile,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generate a completion with conversation history.
    /// </summary>
    /// <param name="systemPrompt">The system prompt defining behavior.</param>
    /// <param name="messages">List of (role, content) tuples for conversation history.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The LLM's response text, or null if disabled/failed.</returns>
    Task<string?> CompleteWithHistoryAsync(
        string systemPrompt,
        IReadOnlyList<(string role, string content)> messages,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generate a completion with conversation history using a specific model profile.
    /// </summary>
    Task<string?> CompleteWithHistoryAsync(
        string systemPrompt,
        IReadOnlyList<(string role, string content)> messages,
        LlmProfile profile,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether embedding generation is available.
    /// </summary>
    bool IsEmbeddingEnabled { get; }

    /// <summary>
    /// Generate an embedding vector for the given text.
    /// Used for semantic similarity search in NPC memories.
    /// </summary>
    /// <param name="text">The text to embed.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The embedding vector as float array, or null if disabled/failed.</returns>
    Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default);
}

/// <summary>
/// Context information for NPC decision-making.
/// Provides a complete view of the NPC's environment.
/// </summary>
public sealed class NpcContext
{
    // NPC's own state
    public required string NpcId { get; init; }
    public required string NpcName { get; init; }
    public required int CurrentHP { get; init; }
    public required int MaxHP { get; init; }
    public required bool InCombat { get; init; }
    public required string? CombatTargetId { get; init; }
    public required string? CombatTargetName { get; init; }

    // Species/type capabilities
    public NpcCapabilities Capabilities { get; init; } = NpcCapabilities.Humanoid;

    // NPC's inventory (items they are carrying)
    public IReadOnlyList<string> Inventory { get; init; } = Array.Empty<string>();

    /// <summary>What the NPC has on, and what it holds in its hands. Not in <see cref="Inventory"/>.</summary>
    public IReadOnlyList<string> Wearing { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Holding { get; init; } = Array.Empty<string>();

    /// <summary>What the NPC sits on, as "a chair" or "the ground", and the kinds of seat that are free in the room.</summary>
    public string? SittingOn { get; init; }
    /// <summary>It sat down or stood up a short while ago, and stays so unless someone asks.</summary>
    public bool JustSatOrStood { get; init; }
    public IReadOnlyList<string> FreeSeats { get; init; } = Array.Empty<string>();
    /// <summary>"ground", or "floor" indoors.</summary>
    public string Ground { get; init; } = "ground";

    // Room information
    public required string RoomId { get; init; }
    public required string RoomName { get; init; }
    public required string RoomDescription { get; init; }
    public required IReadOnlyList<string> RoomExits { get; init; }

    /// <summary>For a room outdoors.</summary>
    public string? TimeAndWeather { get; init; }

    /// <summary>
    /// Maps direction to destination room name (e.g., "north" → "General Store").
    /// </summary>
    public IReadOnlyDictionary<string, string> ExitDestinations { get; init; } = new Dictionary<string, string>();

    // Entities in the room
    public required IReadOnlyList<EntityInfo> PlayersInRoom { get; init; }
    public required IReadOnlyList<EntityInfo> NpcsInRoom { get; init; }
    public required IReadOnlyList<string> ItemsInRoom { get; init; }

    // Local room commands (e.g., "draw water" from well)
    public IReadOnlyList<LocalCommandInfo> LocalRoomCommands { get; init; } = Array.Empty<LocalCommandInfo>();

    // What the NPC has seen, heard and done, oldest first, each with when it happened
    public required IReadOnlyList<string> RecentEvents { get; init; }

    /// <summary>The time now, written like the times in <see cref="RecentEvents"/>.</summary>
    public string? Now { get; init; }

    // Persistent memory and goals (optional)
    public IReadOnlyList<string> LongTermMemories { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> WorldKnowledge { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Drives { get; init; } = Array.Empty<string>();
    public string? GoalSummary { get; init; }

    // Last action feedback (shows results of recent commands)
    public IReadOnlyList<string> LastActionResults { get; init; } = Array.Empty<string>();

    // Recent speech by this NPC (in-memory buffer for immediate repetition prevention)
    public IReadOnlyList<string> RecentSpeech { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Check if this NPC has a specific capability.
    /// </summary>
    public bool Can(NpcCapabilities capability) => (Capabilities & capability) != 0
        && !(Peaceful && (capability & (NpcCapabilities.CanAttack | NpcCapabilities.CanFlee)) != 0);

    /// <summary>A game without the adventure layer: there is nothing to attack or flee from.</summary>
    public bool Peaceful { get; init; }

    /// <summary>
    /// Build a text description of what the NPC sees, suitable for LLM context.
    /// </summary>
    public string BuildEnvironmentDescription()
    {
        var lines = new List<string>();

        // NPC's own status
        var hpPercent = MaxHP > 0 ? (CurrentHP * 100 / MaxHP) : 100;
        var healthDesc = hpPercent switch
        {
            <= 10 => "near death",
            <= 25 => "badly wounded",
            <= 50 => "wounded",
            <= 75 => "slightly hurt",
            _ => "healthy"
        };
        lines.Add($"[Your status: {healthDesc} ({CurrentHP}/{MaxHP} HP)]");

        if (Wearing.Count > 0)
            lines.Add($"[You are wearing: {string.Join(", ", Wearing)}]");
        if (Holding.Count > 0)
            lines.Add($"[You are holding: {string.Join(", ", Holding)}]");

        if (SittingOn is not null)
            lines.Add($"[You are sitting on {SittingOn}.]");

        // NPC's inventory
        if (Inventory.Count > 0)
        {
            lines.Add($"[You are carrying: {string.Join(", ", Inventory)}]");
        }

        if (InCombat && CombatTargetName is not null)
        {
            lines.Add($"[You are in combat with {CombatTargetName}!]");
        }

        // Room description
        lines.Add($"\n[Location: {RoomName}]");
        lines.Add(RoomDescription);
        if (TimeAndWeather is not null)
            lines.Add(TimeAndWeather);

        if (RoomExits.Count > 0)
        {
            lines.Add($"Exits: {string.Join(", ", RoomExits)}");
        }

        // Who's here
        if (PlayersInRoom.Count > 0)
        {
            var playerDescs = PlayersInRoom.Select(p =>
            {
                var name = p.InCombat ? $"{p.Name} (fighting)" : p.Name;
                if (p.Away) name += " (away from the keyboard)";
                return p.Reputation is null ? name : $"{name} ({p.Reputation})";
            });
            lines.Add($"\nPlayers here: {string.Join(", ", playerDescs)}");
            // On lines of their own: what is in brackets after a name is the village's opinion
            foreach (var p in PlayersInRoom.Where(p => p.Pose is not null))
                lines.Add($"{p.Name}'s pose: \"{p.Pose}\"");
            foreach (var p in PlayersInRoom.Where(p => p.SittingOn is not null))
                lines.Add($"{p.Name} is sitting on {p.SittingOn}.");
            foreach (var p in PlayersInRoom.Where(p => p.Looks is not null))
                lines.Add($"{p.Name} looks like: {p.Looks}");
            if (PlayersInRoom.Any(p => p.Looks is not null))
                lines.Add("[You can see how they look. Bring it up only when it fits the talk, when they ask, or when something is new or odd - not in every reply, and not again once you have.]");
            foreach (var p in PlayersInRoom.Where(p => p.Known is not null))
                lines.Add($"What you know of {p.Name} from before: {p.Known}");
            if (PlayersInRoom.Any(p => p.Known is not null))
                lines.Add("[What you know of a player is your own memory. Use it when it fits, never recite it, and never speak of it as a text. Where something newer below says otherwise, the newer counts.]");
            if (PlayersInRoom.Any(p => p.Reputation is not null))
                lines.Add("[What is said in brackets after a player is what the village thinks of them. Let it colour your tone a little (warmer to those who are liked, more careful with those who are distrusted), but never mention it or any score, and never refuse help only because of it.]");
        }

        if (NpcsInRoom.Count > 0)
        {
            // Those fighting are named one by one; the rest as look counts them ("two goblins")
            var npcDescs = RoomView.Group(NpcsInRoom.Where(n => !n.InCombat).Select(n => (n.Name, n.IsProperName)))
                .Concat(NpcsInRoom.Where(n => n.InCombat).Select(n => $"{n.Name} (fighting)"));
            lines.Add($"Others here: {string.Join(", ", npcDescs)}");
        }

        if (ItemsInRoom.Count > 0)
        {
            lines.Add($"Items: {string.Join(", ", RoomView.Group(ItemsInRoom.Select(i => (i, false))))}");
        }

        // Older memories come first, so that what is listed last is what happened last
        if (LongTermMemories.Count > 0)
        {
            lines.Add($"\n[Older memories, oldest first - do NOT repeat them:]");
            foreach (var mem in LongTermMemories.TakeLast(10))
            {
                lines.Add($"- {mem}");
            }
        }

        if (RecentEvents.Count > 0)
        {
            var now = Now is null ? "" : $" It is now {Now}.";
            lines.Add($"\n[What you have seen and heard lately, oldest first, the last line is the newest.{now}]");
            foreach (var evt in RecentEvents)
            {
                lines.Add($"- {evt}");
            }
        }

        // Last action feedback - tell NPC what happened with their previous commands
        if (LastActionResults.Count > 0)
        {
            lines.Add($"\n[Your last action results:]");
            foreach (var result in LastActionResults)
            {
                lines.Add($"- {result}");
            }
        }

        if (Drives.Count > 0)
        {
            lines.Add($"\n[Drives (always-on priorities):]");
            foreach (var d in Drives.Take(5))
            {
                lines.Add($"- {d}");
            }
        }

        if (!string.IsNullOrWhiteSpace(GoalSummary))
        {
            lines.Add($"\n[Goals:]");
            lines.Add($"- {GoalSummary}");
        }

        // Show what the NPC has ALREADY said recently (critical for avoiding repetition)
        if (RecentSpeech.Count > 0)
        {
            lines.Add($"\n[You ALREADY said these things recently, oldest first - NEVER repeat them:]");
            // The list comes newest first
            foreach (var speech in RecentSpeech.Take(5).Reverse())
            {
                lines.Add($"- \"{speech}\"");
            }
        }

        if (WorldKnowledge.Count > 0)
        {
            lines.Add($"\n[World knowledge (shared facts):]");
            foreach (var fact in WorldKnowledge.Take(10))
            {
                lines.Add($"- {fact}");
            }
        }

        return string.Join("\n", lines);
    }

    /// <summary>
    /// Build instructions for LLM about what actions this NPC can take.
    /// Based on species capabilities.
    /// </summary>
    public string BuildActionInstructions()
    {
        var actions = new List<string>();

        if (Can(NpcCapabilities.CanSpeak))
            actions.Add("SPEAK (say words aloud)");
        else
            actions.Add("You CANNOT speak - communicate only through sounds and body language");

        if (Can(NpcCapabilities.CanEmote))
            actions.Add("EMOTE (physical actions, sounds, expressions)");

        if (Can(NpcCapabilities.CanAttack))
            actions.Add("ATTACK (if threatened)");

        if (Can(NpcCapabilities.CanFlee))
            actions.Add("FLEE (if outmatched)");

        if (Can(NpcCapabilities.CanWander) && RoomExits.Count > 0)
        {
            // Show exits with destinations when available
            var exitInfos = RoomExits.Select(dir =>
            {
                if (ExitDestinations.TryGetValue(dir, out var destName))
                    return $"{dir} → {destName}";
                return dir;
            });
            actions.Add($"MOVE via [cmd:go <direction>]: {string.Join(", ", exitInfos)}");
        }

        var lines = new List<string> { "[Available actions:]" };
        lines.AddRange(actions.Select(a => $"- {a}"));

        // Add command markup section if NPC has any action capabilities
        var hasActionCapabilities = Can(NpcCapabilities.CanEmote) || Can(NpcCapabilities.CanSpeak) ||
                                     Can(NpcCapabilities.CanManipulateItems) || Can(NpcCapabilities.CanWander) ||
                                     Can(NpcCapabilities.CanAttack);
        if (hasActionCapabilities)
        {
            lines.Add("");
            lines.Add("[Command Actions - use [cmd:command] markup:]");

            if (Can(NpcCapabilities.CanSpeak))
            {
                lines.Add("- [cmd:say <message>] - speak aloud");
            }

            if (Can(NpcCapabilities.CanEmote))
            {
                lines.Add("- [cmd:emote <action>] - perform an action (e.g., [cmd:emote waves warmly])");
            }

            if (Can(NpcCapabilities.CanManipulateItems))
            {
                // Show available items and targets for commands
                var roomItems = ItemsInRoom.Count > 0 ? string.Join(", ", ItemsInRoom) : "none";
                var invItems = Inventory.Count > 0 ? string.Join(", ", Inventory) : "none";
                var peopleHere = new List<string>();
                peopleHere.AddRange(PlayersInRoom.Select(p => p.Name));
                peopleHere.AddRange(NpcsInRoom.Select(n => n.Name));
                var targets = peopleHere.Count > 0 ? string.Join(", ", peopleHere) : "no one";

                lines.Add($"- [cmd:get <item>] - pick up (room items: {roomItems})");
                lines.Add($"- [cmd:drop <item>] - drop (carrying: {invItems})");
                lines.Add($"- [cmd:give <item> to <name>] - give to someone (here: {targets})");
                lines.Add("- [cmd:equip <item>] - put on clothes you carry, or wield a weapon. When someone you do not dislike gives you clothes and asks you to wear them, put them on: it only takes a moment and goes over what you have on");
                lines.Add("- [cmd:unequip <slot>] - remove equipped item");
                lines.Add("- [cmd:use <item>] - use/consume item");
                if (SittingOn is not null)
                    lines.Add($"- [cmd:stand] - get up from where you sit{(JustSatOrStood ? ", only if someone asks you to: you have just sat down" : "")}. Use this rather than an emote about getting up");
                else
                {
                    var when = JustSatOrStood ? "only if someone asks you to: you have just stood up" : "when you want to rest or are asked to";
                    if (FreeSeats.Count > 0)
                        lines.Add($"- [cmd:sit on <seat>] - sit down, {when} (free here: {string.Join(", ", FreeSeats)}). Use this rather than an emote about sitting down");
                    lines.Add($"- [cmd:sit on {Ground}] - sit down on the {Ground}, {(FreeSeats.Count > 0 ? "when you would rather sit there than on a seat, or are asked to" : when)}");
                }
                lines.Add("  IMPORTANT: Use EXACT names only. No extra words.");
            }

            if (Can(NpcCapabilities.CanWander) && RoomExits.Count > 0)
            {
                lines.Add($"- [cmd:go <direction>] - move (valid directions: {string.Join(", ", RoomExits)})");
            }

            if (Can(NpcCapabilities.CanAttack))
            {
                lines.Add("- [cmd:attack <target>] - attack someone");
            }

            if (Can(NpcCapabilities.CanFlee))
            {
                lines.Add("- [cmd:flee] - flee from combat");
            }

            // Local room commands (e.g., well, forge)
            if (Can(NpcCapabilities.CanManipulateItems) && LocalRoomCommands.Count > 0)
            {
                foreach (var localCmd in LocalRoomCommands)
                {
                    lines.Add($"- [cmd:{localCmd.Name}] - {localCmd.Description}");
                }
            }
        }

        return string.Join("\n", lines);
    }
}

/// <summary>
/// Information about an entity (player or NPC) in a room.
/// </summary>
public sealed class EntityInfo
{
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>Listed by name ("Lily"), not counted with others like it.</summary>
    public bool IsProperName { get; init; }

    public string? Pose { get; init; }

    /// <summary>A player who has stepped away from the keyboard.</summary>
    public bool Away { get; init; }
    public required bool InCombat { get; init; }
    public int? HP { get; init; }
    public int? MaxHP { get; init; }

    /// <summary>What the village thinks of this player, when it has an opinion (null for a stranger).</summary>
    public string? Reputation { get; init; }

    /// <summary>The body and clothes of a player in words from the game, never the player's own.</summary>
    public string? Looks { get; set; }

    /// <summary>What the NPC knows and thinks of this player from before.</summary>
    public string? Known { get; set; }

    /// <summary>What they sit on, as "a chair" or "the ground".</summary>
    public string? SittingOn { get; init; }
}

/// <summary>
/// Parsed action from LLM response.
/// </summary>
public sealed class NpcAction
{
    public NpcActionType Type { get; init; }
    public string? Target { get; init; }
    public string? Message { get; init; }

    public static NpcAction Idle => new() { Type = NpcActionType.Idle };
    public static NpcAction Say(string message) => new() { Type = NpcActionType.Say, Message = message };
    public static NpcAction Emote(string message) => new() { Type = NpcActionType.Emote, Message = message };
    public static NpcAction Attack(string target) => new() { Type = NpcActionType.Attack, Target = target };
    public static NpcAction Flee => new() { Type = NpcActionType.Flee };
}

/// <summary>
/// Types of actions an NPC can take.
/// </summary>
public enum NpcActionType
{
    Idle,
    Say,
    Emote,
    Attack,
    Flee,
    Give,
    Trade
}
