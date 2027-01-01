using JitRealm.Mud.AI;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Security;
using Microsoft.Extensions.Logging;
using Pgvector;

namespace JitRealm.Mud;

/// <summary>
/// Implementation of IMudContext, providing world code access to driver services.
/// Internally holds WorldState but only exposes sandboxed access to world code.
/// </summary>
public sealed class MudContext : IMudContext
{
    // How much of its history an NPC is shown
    private const int PromptEvents = 30;
    private const int PromptEventChars = 3000;

    /// <summary>
    /// Internal reference to the full WorldState (not exposed to world code).
    /// </summary>
    private readonly WorldState _internalWorld;

    /// <summary>
    /// Optional LLM service for AI-powered NPCs.
    /// </summary>
    private readonly ILlmService? _llmService;

    /// <summary>
    /// Sandboxed world access exposed to world code.
    /// </summary>
    public ISandboxedWorldAccess World { get; }

    public required IStateStore State { get; init; }
    public IClock Clock { get; }

    /// <summary>
    /// The ID of the current object this context is associated with.
    /// </summary>
    public string? CurrentObjectId { get; init; }

    /// <summary>
    /// The room ID where this context's object is located (for Say/Emote).
    /// For rooms, this is typically the room's own ID.
    /// </summary>
    public string? RoomId { get; init; }

    /// <summary>
    /// Creates a new MudContext with the specified world state.
    /// </summary>
    /// <param name="world">The internal world state.</param>
    /// <param name="clock">The clock for time access.</param>
    /// <param name="llmService">Optional LLM service for AI NPCs.</param>
    public MudContext(WorldState world, IClock clock, ILlmService? llmService = null)
    {
        _internalWorld = world;
        Clock = clock;
        _llmService = llmService;
        World = new SandboxedWorldAccess(world, clock);
    }

    public void Tell(string targetId, string message)
    {
        var fromId = CurrentObjectId ?? "unknown";
        _internalWorld.Messages.Enqueue(new MudMessage(fromId, targetId, MessageType.Tell, message, null));
    }

    public void Notify(string targetId, string message)
    {
        var fromId = CurrentObjectId ?? "unknown";
        _internalWorld.Messages.Enqueue(new MudMessage(fromId, targetId, MessageType.Notice, message, null));
    }

    public void Say(string message) => Broadcast(message, speech: true);

    public void Emote(string action) => Broadcast(action, speech: false);

    // A living says and does things itself; a room or a thing just gives its words or sounds
    private void Broadcast(string text, bool speech)
    {
        // Use RoomId, or try to find it via ContainerRegistry for the current object
        var id = CurrentObjectId;
        var roomId = RoomId ?? (id is not null ? _internalWorld.Containers.GetContainer(id) : null)
            // A room that speaks is in no container; it is heard in itself
            ?? (id is not null && _internalWorld.Objects?.Get<IMudObject>(id) is IRoom ? id : null);
        if (roomId is null)
            return;

        if (id is null || _internalWorld.Objects?.Get<IMudObject>(id) is not ILiving)
        {
            _internalWorld.Notifier.Publish(new Happening
            {
                Kind = HappeningKind.Ambient,
                RoomId = roomId,
                Template = "$s",
                Text = text
            });
        }
        else if (speech)
        {
            _internalWorld.Notifier.Publish(new Happening
            {
                Kind = HappeningKind.Speech,
                RoomId = roomId,
                Template = "$N $vsay: $s",
                ActorId = id,
                Text = text
            });
        }
        else
        {
            // What an NPC does by the words of its emote it does in the room as well
            text = _internalWorld.NpcCommands.WithPosture(id, text);
            if (text.Length == 0)
                return;

            // "You emote: collapses ..." for the one doing it, since the words are already in third person
            Commands.Social.Mentions.Publish(_internalWorld, roomId, id, "$s", text, "$N $vemote: $s");
        }
    }

    public void Act(string actorId, string template, string? targetId = null, string? thing = null,
        string? text = null, HappeningKind kind = HappeningKind.Action, string? own = null)
    {
        if (_internalWorld.Containers.GetContainer(actorId) is not { } roomId)
            return;

        _internalWorld.Notifier.Publish(new Happening
        {
            Kind = kind,
            RoomId = roomId,
            Template = template,
            OwnTemplate = own,
            ActorId = actorId,
            TargetId = targetId,
            Object = thing,
            Text = text
        });
    }

    public long CallOut(string methodName, TimeSpan delay, params object?[] args)
    {
        var targetId = CurrentObjectId ?? throw new InvalidOperationException("No current object for CallOut");
        return _internalWorld.CallOuts.Schedule(targetId, methodName, delay, args.Length > 0 ? args : null);
    }

    public long Every(string methodName, TimeSpan interval, params object?[] args)
    {
        var targetId = CurrentObjectId ?? throw new InvalidOperationException("No current object for Every");
        return _internalWorld.CallOuts.ScheduleEvery(targetId, methodName, interval, args.Length > 0 ? args : null);
    }

    public bool CancelCallOut(long calloutId)
    {
        return _internalWorld.CallOuts.Cancel(calloutId);
    }

    public bool DealDamage(string targetId, int amount)
    {
        if (_internalWorld.Objects is null || !_internalWorld.AdventureEnabled)
            return false;

        var target = _internalWorld.Objects.Get<ILiving>(targetId);
        if (target is null)
            return false;

        // Create a context for the target object
        var roomId = _internalWorld.Containers.GetContainer(targetId);
        var targetCtx = _internalWorld.CreateContext(targetId, Clock, roomId);

        var wasAlive = target.IsAlive;
        target.TakeDamage(amount, CurrentObjectId, targetCtx);

        // A kill by a spell or a trap counts like a kill in a fight
        if (wasAlive && !target.IsAlive)
            CombatRewards.HandleDeath(_internalWorld, Clock, CurrentObjectId, targetId, roomId);

        return true;
    }

    public bool Attack(string targetId)
    {
        if (CurrentObjectId is not { } attackerId || attackerId == targetId)
            return false;

        var attacker = _internalWorld.Objects?.Get<ILiving>(attackerId);
        var target = _internalWorld.Objects?.Get<ILiving>(targetId);
        if (attacker is not { IsAlive: true } || target is not { IsAlive: true })
            return false;

        var roomId = _internalWorld.Containers.GetContainer(attackerId);
        if (roomId is null || roomId != _internalWorld.Containers.GetContainer(targetId))
            return false;

        if (CombatRules.RefusalReason(_internalWorld, attackerId, targetId) is not null)
            return false;

        if (!_internalWorld.Combat.Engage(attackerId, targetId, Clock.Now))
            return false;

        // Everyone in the room sees it start
        CombatLines.Attack(_internalWorld, attackerId, targetId, roomId,
            new RoomEvent { Type = RoomEventType.Combat, ActorId = attackerId, ActorName = RoomEvents.NameOf(_internalWorld, attackerId), Target = RoomEvents.NameOf(_internalWorld, targetId), TargetId = targetId }); return true;
    }

    public async Task<string?> SpawnAsync(string blueprintId, string containerId)
    {
        if (_internalWorld.Objects is null)
            return null;

        try
        {
            var obj = await _internalWorld.Objects.CloneAsync<IMudObject>(blueprintId, _internalWorld);
            _internalWorld.Containers.Add(containerId, obj.Id);
            return obj.Id;
        }
        catch (Exception ex)
        {
            Log.For("World").LogError(ex, "Failed to spawn {BlueprintId} in {ContainerId}", blueprintId, containerId);
            return null;
        }
    }

    public bool HealTarget(string targetId, int amount)
    {
        if (_internalWorld.Objects is null)
            return false;

        var target = _internalWorld.Objects.Get<ILiving>(targetId);
        if (target is null)
            return false;

        // Create a context for the target object
        var targetCtx = _internalWorld.CreateContext(targetId, Clock, _internalWorld.Containers.GetContainer(targetId));

        target.Heal(amount, targetCtx);
        return true;
    }

    public bool Move(string objectId, string destinationId)
    {
        if (_internalWorld.Objects is null)
            return false;

        var obj = _internalWorld.Objects.Get<IMudObject>(objectId);
        if (obj is null)
            return false;

        // Call OnDrop if moving from a living's inventory
        var currentContainer = _internalWorld.Containers.GetContainer(objectId);
        if (currentContainer is not null && obj is ICarryable carryable)
        {
            var containerObj = _internalWorld.Objects.Get<ILiving>(currentContainer);
            if (containerObj is not null)
            {
                // Create context for the item
                var itemCtx = _internalWorld.CreateContext(
                    objectId,
                    Clock,
                    roomIdOverride: _internalWorld.Containers.GetContainer(currentContainer));
                carryable.OnDrop(itemCtx, currentContainer);
            }
        }

        // COIN MERGE: If moving a coin to a container that already has coins of same material, merge
        if (obj is ICoin incomingCoin)
        {
            var existingCoinId = FindCoinPile(destinationId, incomingCoin.Material);
            if (existingCoinId is not null && existingCoinId != objectId)
            {
                // Add amount to existing pile
                var existingState = _internalWorld.Objects.GetStateStore(existingCoinId);
                var existingAmount = existingState?.Get<int>("amount") ?? 0;
                existingState?.Set("amount", existingAmount + incomingCoin.Amount);

                // Remove incoming coin from container and destruct
                _internalWorld.Containers.Remove(objectId);
                _internalWorld.Objects.Destruct(objectId, _internalWorld);

                return true;  // Merged successfully
            }
        }

        // Move the object
        _internalWorld.Containers.Move(objectId, destinationId);

        // Call OnGet if moving to a living's inventory
        if (obj is ICarryable carryable2)
        {
            var destObj = _internalWorld.Objects.Get<ILiving>(destinationId);
            if (destObj is not null)
            {
                // Create context for the item
                var itemCtx = _internalWorld.CreateContext(
                    objectId,
                    Clock,
                    roomIdOverride: _internalWorld.Containers.GetContainer(destinationId));
                carryable2.OnGet(itemCtx, destinationId);
            }
        }

        return true;
    }

    /// <summary>
    /// Find a coin pile of specific material in a container.
    /// </summary>
    private string? FindCoinPile(string containerId, CoinMaterial material)
    {
        var contents = _internalWorld.Containers.GetContents(containerId);
        foreach (var itemId in contents)
        {
            var coin = _internalWorld.Objects?.Get<ICoin>(itemId);
            if (coin?.Material == material)
                return itemId;
        }
        return null;
    }

    public int GetContainerWeight(string containerId)
    {
        if (_internalWorld.Objects is null)
            return 0;

        int totalWeight = 0;
        var contents = _internalWorld.Containers.GetContents(containerId);
        foreach (var itemId in contents)
        {
            var item = _internalWorld.Objects.Get<IItem>(itemId);
            if (item is not null)
            {
                totalWeight += item.Weight;
            }
        }
        return totalWeight;
    }

    public IReadOnlyCollection<string> GetInventory()
    {
        if (CurrentObjectId is null)
            return Array.Empty<string>();

        return _internalWorld.Containers.GetContents(CurrentObjectId);
    }

    public string? FindItem(string name, string containerId)
    {
        if (_internalWorld.Objects is null)
            return null;

        // Strip leading quantity from search (e.g., "5 gold coins" -> "gold coins")
        var normalizedName = StripQuantityPrefix(name.ToLowerInvariant());
        var contents = _internalWorld.Containers.GetContents(containerId);

        // Multi-pass search: prioritize better matches
        // Pass 1: Exact name or alias match
        foreach (var itemId in contents)
        {
            var obj = _internalWorld.Objects.Get<IMudObject>(itemId);
            if (obj is null) continue;

            if (obj.Name.Equals(normalizedName, StringComparison.OrdinalIgnoreCase))
                return itemId;

            if (obj is IItem item)
            {
                foreach (var alias in item.Aliases)
                {
                    if (alias.Equals(normalizedName, StringComparison.OrdinalIgnoreCase))
                        return itemId;
                }
            }
        }

        // Pass 2: Name/alias contains search term (e.g., "gold" matches "gold coin")
        foreach (var itemId in contents)
        {
            var obj = _internalWorld.Objects.Get<IMudObject>(itemId);
            if (obj is null) continue;

            if (obj.Name.ToLowerInvariant().Contains(normalizedName))
                return itemId;

            if (obj is IItem item)
            {
                foreach (var alias in item.Aliases)
                {
                    if (alias.ToLowerInvariant().Contains(normalizedName))
                        return itemId;
                }

                if (item.ShortDescription.ToLowerInvariant().Contains(normalizedName))
                    return itemId;
            }
        }

        // Pass 3: Search term contains alias (weakest match, but skip generic terms like "coin")
        // Only allow this for longer, more specific aliases (4+ chars)
        foreach (var itemId in contents)
        {
            var obj = _internalWorld.Objects.Get<IMudObject>(itemId);
            if (obj is not IItem item) continue;

            foreach (var alias in item.Aliases)
            {
                var lowerAlias = alias.ToLowerInvariant();
                // Only match if alias is specific enough (not generic like "coin")
                // "copper coins" must not fall back on a pile of gold because both are "coins"
                if (lowerAlias is "coin" or "coins" or "money")
                    continue;

                if (lowerAlias.Length >= 4 && normalizedName.Contains(lowerAlias))
                    return itemId;
            }
        }

        return null;
    }

    /// <summary>
    /// Strip a leading numeric quantity from a search string.
    /// E.g., "5 gold coins" -> "gold coins", "1 silver coin" -> "silver coin"
    /// </summary>
    private static string StripQuantityPrefix(string input)
    {
        var trimmed = input.TrimStart();
        var spaceIndex = trimmed.IndexOf(' ');
        if (spaceIndex > 0)
        {
            var firstWord = trimmed[..spaceIndex];
            if (int.TryParse(firstWord, out _))
            {
                return trimmed[(spaceIndex + 1)..].TrimStart();
            }
        }
        return input;
    }

    // LLM methods

    public bool IsLlmEnabled =>
        (_llmService?.IsEnabled ?? false) &&
        !(_internalWorld.PauseLlmWithoutPlayers && _internalWorld.Sessions.Count == 0);

    public async Task<string?> LlmCompleteAsync(string systemPrompt, string userMessage)
    {
        if (_llmService is null || !IsLlmEnabled)
        {
            return null;
        }

        var debugger = _internalWorld.LlmDebugger;
        var npcId = CurrentObjectId ?? "unknown";

        debugger?.LogRequest(npcId, null, systemPrompt, userMessage);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var response = await _llmService.CompleteAsync(systemPrompt, userMessage);

        sw.Stop();
        debugger?.LogResponse(npcId, response, (int)sw.ElapsedMilliseconds);

        return response;
    }

    public bool TryUseLlmReply(string actorId)
    {
        if (_internalWorld.Objects?.Get<IMudObject>(actorId) is not IPlayer player)
            return true;

        return _internalWorld.LlmReplies.TryUse(player.PlayerName ?? actorId, Clock.Now);
    }

    public async Task<NpcContext> BuildNpcContextAsync(ILiving npc, string? focalPlayerName = null, string? memoryQueryText = null)
    {
        var npcId = (npc as IMudObject)?.Id ?? CurrentObjectId ?? "unknown";
        var roomId = RoomId ?? _internalWorld.Containers.GetContainer(npcId);

        // Get room info
        var room = roomId is not null ? _internalWorld.Objects?.Get<IRoom>(roomId) : null;
        // The same picture of the room as a player gets from look
        var view = room is null ? null : RoomView.Of(_internalWorld, room, npcId);
        var roomName = view?.Name ?? "Unknown Location";
        var roomDescription = view?.Description ?? "You cannot see anything.";
        var roomExits = view?.Exits.ToList() ?? new List<string>();

        // Get local room commands (e.g., "draw" for well)
        var localRoomCommands = (room is IHasCommands roomWithCommands)
            ? roomWithCommands.LocalCommands.ToList()
            : new List<LocalCommandInfo>();

        // Get combat info
        var inCombat = _internalWorld.Combat.IsInCombat(npcId);
        var combatTargetId = inCombat ? _internalWorld.Combat.GetCombatTarget(npcId) : null;
        var combatTargetName = combatTargetId is not null
            ? GetEntityName(combatTargetId)
            : null;

        // Get entities in room
        var players = new List<EntityInfo>();
        var npcs = new List<EntityInfo>();
        var items = new List<string>();

        foreach (var entry in view?.Present ?? [])
        {
            var obj = _internalWorld.Objects?.Get<IMudObject>(entry.Id);
            if (entry.Kind == RoomViewKind.Thing)
            {
                items.Add(entry.Name);
                continue;
            }

            if (obj is not ILiving living)
                continue;

            var info = new EntityInfo
            {
                Id = entry.Id,
                Name = entry.Name,
                IsProperName = entry.IsProperName,
                Pose = entry.Pose is null ? null : PromptText.Neutralize(MessageText.Clean(entry.Pose)),
                Away = entry.Away,
                SittingOn = entry.Seat,
                InCombat = _internalWorld.Combat.IsInCombat(entry.Id),
                HP = living.HP,
                MaxHP = living.MaxHP,
                Reputation = entry.Kind == RoomViewKind.Player ? _internalWorld.Reputation?.NoteFor(entry.Name) : null
            };
            (entry.Kind == RoomViewKind.Player ? players : npcs).Add(info);
        }

        // How the players look and what the NPC knows of them: of a few only, whom it is about first
        foreach (var info in players.OrderByDescending(p => p.Name == focalPlayerName).Take(MaxLooksInPrompt).ToList())
        {
            if (_internalWorld.Objects?.Get<IMudObject>(info.Id) is { } person)
                info.Looks = LooksOf(person);
            info.Known = _internalWorld.Summaries.TextFor(npcId, info.Name);
        }

        // Get NPC's inventory
        var inventory = new List<string>();
        if (_internalWorld.Objects is not null)
        {
            var npcContents = _internalWorld.Containers.GetContents(npcId);
            foreach (var itemId in npcContents.Where(id => !_internalWorld.Equipment.IsEquipped(id)))
            {
                var item = _internalWorld.Objects.Get<IItem>(itemId);
                if (item is not null)
                {
                    inventory.Add(item.ShortDescription);
                }
            }
        }

        // What the NPC has seen, heard and done, with when it happened
        var now = _internalWorld.Clock.Now;
        var seen = _internalWorld.History.Recent(npcId, PromptEvents).ToList();
        var recentEvents = seen.Select(e => $"[{NpcHistory.When(e.OccurredAt, now)}] {PromptText.Neutralize(e.Text)}").ToList();
        while (recentEvents.Count > 1 && recentEvents.Sum(l => l.Length) > PromptEventChars)
        {
            recentEvents.RemoveAt(0);
            seen.RemoveAt(0);
        }

        // A memory from the time the list covers is about something already in it
        var listedSince = seen.Count > 0 ? seen[0].OccurredAt.AddSeconds(-2) : DateTimeOffset.MaxValue;

        // Get capabilities if NPC implements ILlmNpc
        var capabilities = (npc is ILlmNpc llmNpc)
            ? llmNpc.Capabilities
            : NpcCapabilities.Humanoid;

        // Long-term per-NPC memory + world KB (optional)
        var longTermMemories = Array.Empty<string>();
        var worldFacts = Array.Empty<string>();
        var drives = new List<string>();
        string? goalSummary = null;
        int goalCount = 0;

        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is not null)
        {
            try
            {
                // Goals (small; include a few top priorities)
                var goals = await memorySystem.Goals.GetAllAsync(npcId);

                // A living that has no goal gets its default one
                if (goals.Count == 0 && await NpcDefaults.EnsureDefaultGoalAsync(npcId, npc, memorySystem))
                {
                    _internalWorld.LlmDebugger?.LogGoalChange(npcId, "initialized_default", (npc as IHasDefaultGoal)?.DefaultGoalType ?? "", (npc as IHasDefaultGoal)?.DefaultGoalTarget);
                    goals = await memorySystem.Goals.GetAllAsync(npcId);
                }

                if (goals.Count > 0)
                {
                    var activeGoals = goals
                        .Where(g => string.Equals(g.Status, "active", StringComparison.OrdinalIgnoreCase))
                        .OrderBy(g => g.Importance)
                        .Take(5)  // Show up to 5 goals to LLM
                        .ToList();

                    // Note: Plan templates from IHasDefaultNeeds are now applied in living.cs
                    // at the correct time (before HasPlan check) using SetGoalPlanAsync

                    goalCount = activeGoals.Count;
                    if (goalCount > 0)
                    {
                        var goalParts = activeGoals.Select(g =>
                        {
                            var plan = GoalPlan.FromParams(g.Params);
                            var planSummary = plan.HasPlan ? $" ({plan.GetContextSummary()})" : "";

                            return string.IsNullOrWhiteSpace(g.TargetPlayer)
                                ? $"[{g.Importance}] {g.GoalType}{planSummary}"
                                : $"[{g.Importance}] {g.GoalType} -> {g.TargetPlayer}{planSummary}";
                        });
                        goalSummary = string.Join("; ", goalParts);
                    }
                }

                // Memories (bounded)
                var memTopK = memorySystem.DefaultMemoryTopK;

                // Semantic query embedding (optional)
                Vector? queryEmbedding = null;
                if (!string.IsNullOrWhiteSpace(memoryQueryText) && memorySystem.IsSemanticSearchEnabled)
                {
                    queryEmbedding = await memorySystem.EmbedQueryAsync(memoryQueryText);
                }

                var mems = await memorySystem.NpcMemory.RecallAsync(new NpcMemoryRecallQuery(
                    NpcId: npcId,
                    SubjectPlayer: focalPlayerName,
                    Tags: Array.Empty<string>(),
                    TopK: memTopK,
                    CandidateLimit: memorySystem.CandidateLimit,
                    QueryEmbedding: queryEmbedding));
                longTermMemories = mems
                    .Where(m => m.CreatedAt < listedSince)
                    .OrderBy(m => m.CreatedAt)
                    .Select(m => $"[{NpcHistory.When(m.CreatedAt, now)}] {m.Kind}: {PromptText.Neutralize(m.Content)}")
                    .ToArray();

                // World KB (semantic search with NPC + area filtering)
                var kbTags = new List<string>();
                if (roomId is not null)
                {
                    kbTags.Add($"room:{roomId}");
                    // Extract area from path (e.g., "Rooms/shop.cs" -> "rooms")
                    var pathParts = roomId.Split('/');
                    if (pathParts.Length > 0)
                        kbTags.Add($"area:{pathParts[0].ToLowerInvariant()}");
                }

                // Add room aliases as tags (e.g., "shop", "store", "general store")
                if (room?.Aliases is { Count: > 0 } aliases)
                {
                    foreach (var alias in aliases)
                        kbTags.Add(alias.ToLowerInvariant());
                }

                // Build semantic query text from focal point or room context
                var kbQueryText = memoryQueryText ?? focalPlayerName;
                if (string.IsNullOrWhiteSpace(kbQueryText) && room is not null)
                {
                    kbQueryText = $"knowledge about {room.Name}";
                }

                var kbQuery = new WorldKbSearchQuery(
                    QueryText: kbQueryText,
                    Tags: kbTags.Count > 0 ? kbTags : null,
                    NpcId: npcId,
                    TopK: memorySystem.DefaultKbTopK);

                var kb = await memorySystem.WorldKnowledge.SearchAsync(kbQuery);
                if (kb.Count > 0)
                {
                    worldFacts = kb
                        .Select(e => $"{e.Key}: {e.Value.ToString()}")
                        .ToArray();
                }
            }
            catch (Exception ex)
            {
                Log.For("Memory").LogWarning(ex, "Failed to retrieve memory/goal/KB for {NpcId}", npcId);
            }
        }

        // Drives / needs
        // Always include survive as top drive, but prefer persisted needs list when available.
        try
        {
            var memorySystem2 = _internalWorld.MemorySystem;
            if (memorySystem2 is not null)
            {
                var needs = await memorySystem2.Needs.GetAllAsync(npcId);
                foreach (var n in needs.OrderBy(n => n.Level))
                {
                    drives.Add($"{n.NeedType} (level {n.Level})");
                }
            }
        }
        catch
        {
            // Ignore; fall back below
        }

        // Ensure survive shows urgency based on combat/health (even if needs aren't available yet).
        var hpPercent2 = npc.MaxHP > 0 ? (npc.HP * 100 / npc.MaxHP) : 100;
        var surviveUrgency = (inCombat || hpPercent2 <= 25)
            ? "survive: critical (seek safety, flee/defend)"
            : hpPercent2 <= 50
                ? "survive: injured (be cautious, avoid risk)"
                : "survive: stable";

        // Put survive first, de-duping any persisted "survive (level 1)" entry.
        drives.RemoveAll(d => d.StartsWith("survive", StringComparison.OrdinalIgnoreCase));
        drives.Insert(0, surviveUrgency);

        // Log context retrieval statistics
        _internalWorld.LlmDebugger?.LogContext(
            npcId,
            memoryCount: longTermMemories.Length,
            goalCount: goalCount,
            needCount: drives.Count,
            kbCount: worldFacts.Length);

        // Get last command results for feedback (and clear them so they're only shown once)
        var npcStateStore = _internalWorld.Objects?.GetStateStore(npcId);
        var lastActionResults = NpcCommandExecutor.GetAndClearCommandResults(npcStateStore);

        // Get recent speech from in-memory buffer (for immediate repetition prevention)
        var recentSpeech = _internalWorld.NpcRecentActions.GetRecentSpeech(npcId, maxCount: 5);

        var (wearing, holding) = _internalWorld.Looks.Worn(_internalWorld, npc);

        return new NpcContext
        {
            Wearing = wearing,
            Holding = holding,
            SittingOn = Social.Sitting.SeatOf(_internalWorld, npcId),
            JustSatOrStood = _internalWorld.NpcCommands.HasJustSatOrStood(npcId),
            Ground = roomId is not null && Social.Sitting.Ground(_internalWorld, roomId) == "the floor" ? "floor" : "ground",
            FreeSeats = roomId is null ? [] : _internalWorld.Seats.FreeIn(roomId).Select(s => s.Name).Distinct().ToList(),
            Peaceful = !_internalWorld.AdventureEnabled,
            NpcId = npcId,
            NpcName = (npc as IMudObject)?.Name ?? "Unknown",
            CurrentHP = npc.HP,
            MaxHP = npc.MaxHP,
            InCombat = inCombat,
            CombatTargetId = combatTargetId,
            CombatTargetName = combatTargetName,
            Capabilities = capabilities,
            Inventory = inventory,
            RoomId = roomId ?? "unknown",
            RoomName = roomName,
            RoomDescription = roomDescription,
            TimeAndWeather = view?.Sky,
            RoomExits = roomExits,
            PlayersInRoom = players,
            NpcsInRoom = npcs,
            ItemsInRoom = items,
            LocalRoomCommands = localRoomCommands,
            RecentEvents = recentEvents,
            Now = NpcHistory.When(now, now),
            LongTermMemories = longTermMemories,
            WorldKnowledge = worldFacts,
            Drives = drives,
            GoalSummary = goalSummary,
            LastActionResults = lastActionResults,
            RecentSpeech = recentSpeech
        };
    }

    public void RememberInteraction(RoomEvent roomEvent)
    {
        var npcId = CurrentObjectId;
        var memorySystem = _internalWorld.MemorySystem;
        if (npcId is null || memorySystem is null)
            return;

        var roomId = RoomId ?? _internalWorld.Containers.GetContainer(npcId);
        if (roomId is null)
            return;

        var write = MemoryPromotionRules.CreateInteractionMemory(_internalWorld, npcId, roomEvent, roomId, memorySystem.Retention);
        if (write is not null)
            memorySystem.TryEnqueueMemoryWrite(write);
    }

    private const int MaxLooksInPrompt = 5;

    // "a man with short brown hair, wearing a blue shirt and a straw hat"
    private string? LooksOf(IMudObject person)
    {
        var (wearing, holding) = _internalWorld.Looks.Worn(_internalWorld, person);
        var parts = new[]
        {
            _internalWorld.Looks.Describe(person),
            wearing.Count > 0 ? $"wearing {Grammar.JoinList(wearing)}" : null,
            holding.Count > 0 ? $"holding {Grammar.JoinList(holding)}" : null
        }.OfType<string>().ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts) + ".";
    }

    private string GetEntityName(string entityId)
    {
        // Check if it's a player first
        var session = _internalWorld.Sessions.GetByPlayerId(entityId);
        if (session?.PlayerName is not null)
            return session.PlayerName;

        // Otherwise get the object name
        var obj = _internalWorld.Objects?.Get<IMudObject>(entityId);
        return obj?.Name ?? entityId;
    }

    // NPC command execution

    public async Task<bool> ExecuteCommandAsync(string command)
    {
        if (CurrentObjectId is null)
            return false;

        return await _internalWorld.NpcCommands.ExecuteAsync(CurrentObjectId, command);
    }

    public async Task ExecuteLlmResponseAsync(string response, bool canSpeak, bool canEmote, string? interactorId = null)
    {
        if (CurrentObjectId is null)
            return;

        await _internalWorld.NpcCommands.ExecuteLlmResponseAsync(CurrentObjectId, response, canSpeak, canEmote, interactorId);
    }

    // Coin methods

    public int GetCopperValue(string containerId)
    {
        return CoinHelper.GetTotalCopperValue(_internalWorld, containerId);
    }

    public async Task AddCoinsAsync(string containerId, int copperAmount)
    {
        if (copperAmount <= 0)
            return;

        // Calculate optimal breakdown
        var gold = copperAmount / 10000;
        var remaining = copperAmount % 10000;
        var silver = remaining / 100;
        var copper = remaining % 100;

        // Add each denomination
        if (gold > 0)
            await CoinHelper.AddCoinsAsync(_internalWorld, containerId, gold, CoinMaterial.Gold);
        if (silver > 0)
            await CoinHelper.AddCoinsAsync(_internalWorld, containerId, silver, CoinMaterial.Silver);
        if (copper > 0)
            await CoinHelper.AddCoinsAsync(_internalWorld, containerId, copper, CoinMaterial.Copper);
    }

    public async Task<bool> DeductCoinsAsync(string containerId, int copperAmount)
    {
        return await CoinHelper.DeductCoinsAsync(_internalWorld, containerId, copperAmount);
    }

    // Goal methods

    public async Task<bool> SetGoalAsync(string goalType, string? targetPlayer = null, string status = "active", int importance = 50, string? source = null)
    {
        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is null || CurrentObjectId is null)
            return false;

        // Drives are not persisted as goals.
        if (string.Equals(goalType, "survive", StringComparison.OrdinalIgnoreCase))
            return false;

        // Setting a goal the NPC already has keeps its plan
        var existing = (await memorySystem.Goals.GetAllAsync(CurrentObjectId))
            .FirstOrDefault(g => string.Equals(g.GoalType, goalType, StringComparison.OrdinalIgnoreCase));

        var goal = new NpcGoal(
            NpcId: CurrentObjectId,
            GoalType: existing?.GoalType ?? goalType,
            TargetPlayer: targetPlayer,
            Params: existing?.Params ?? NpcDefaults.WithSource(System.Text.Json.JsonElement.Parse("{}"), source),
            Status: status,
            Importance: importance,
            UpdatedAt: DateTimeOffset.UtcNow);

        await memorySystem.Goals.UpsertAsync(goal);
        return true;
    }

    public async Task<bool> SyncDefaultsAsync(bool force = false)
    {
        var memorySystem = _internalWorld.MemorySystem;
        var id = CurrentObjectId;
        if (memorySystem is null || id is null)
            return false;

        var npc = _internalWorld.Objects?.Get<IMudObject>(id);
        return npc is not null && await NpcDefaults.SyncAsync(id, npc, State, memorySystem, force);
    }

    public async Task<bool> ClearGoalAsync(string goalType)
    {
        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is null || CurrentObjectId is null)
            return false;

        await memorySystem.Goals.ClearAsync(CurrentObjectId, goalType);
        return true;
    }

    public async Task<bool> ClearAllGoalsAsync(bool preserveSurvival = true)
    {
        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is null || CurrentObjectId is null)
            return false;

        // Survive is a drive, not a goal. Clear all goals (including any legacy survive rows).
        await memorySystem.Goals.ClearAllAsync(CurrentObjectId, preserveSurvival: false);
        return true;
    }

    public async Task<NpcGoal?> GetGoalAsync()
    {
        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is null || CurrentObjectId is null)
            return null;

        return await memorySystem.Goals.GetAsync(CurrentObjectId);
    }

    public async Task<IReadOnlyList<NpcGoal>> GetAllGoalsAsync()
    {
        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is null || CurrentObjectId is null)
            return Array.Empty<NpcGoal>();

        return await memorySystem.Goals.GetAllAsync(CurrentObjectId);
    }

    public StepEvaluation? EvaluateGoalStep(NpcGoal goal, string stepText)
    {
        if (CurrentObjectId is null)
            return null;

        return _internalWorld.GoalEvaluators.TryEvaluate(CurrentObjectId, goal, stepText, _internalWorld);
    }

    public async Task<bool> AdvanceGoalStepAsync(string goalType) =>
        await ChangePlanAsync(goalType, plan => plan.CompleteCurrentStep(), "step_done_auto");

    public async Task<bool> SkipGoalStepAsync(string goalType) =>
        await ChangePlanAsync(goalType, plan => plan.SkipCurrentStep(), "step_skip_auto");

    // Changes the plan of a goal as one step against the stored params; a finished plan clears the goal
    private async Task<bool> ChangePlanAsync(string goalType, Action<GoalPlan> change, string logAction)
    {
        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is null || CurrentObjectId is null)
            return false;

        var goal = (await memorySystem.Goals.GetAllAsync(CurrentObjectId))
            .FirstOrDefault(g => string.Equals(g.GoalType, goalType, StringComparison.OrdinalIgnoreCase));

        if (goal is null)
            return false;

        GoalPlan? changed = null;
        await memorySystem.Goals.ModifyParamsAsync(CurrentObjectId, goal.GoalType, current =>
        {
            var plan = GoalPlan.FromParams(current);
            if (!plan.HasPlan || plan.IsComplete)
                return null;

            change(plan);
            changed = plan;
            return plan.ToParams(current);
        });

        if (changed is null)
            return false;

        if (changed.IsComplete)
        {
            await memorySystem.Goals.ClearAsync(CurrentObjectId, goal.GoalType);
            _internalWorld.LlmDebugger?.LogGoalChange(CurrentObjectId, "plan_complete", goal.GoalType);

            // A default goal that was carried out comes back, as it does after [goal:done]
            var npc = _internalWorld.Objects?.Get<IMudObject>(CurrentObjectId);
            if (npc is IHasDefaultGoal d && string.Equals(d.DefaultGoalType, goal.GoalType, StringComparison.OrdinalIgnoreCase) &&
                await NpcDefaults.EnsureDefaultGoalAsync(CurrentObjectId, npc, memorySystem))
                _internalWorld.LlmDebugger?.LogGoalChange(CurrentObjectId, "restored_default", goal.GoalType);
        }
        else
        {
            _internalWorld.LlmDebugger?.LogGoalChange(CurrentObjectId, logAction, goal.GoalType, changed.CurrentStepText ?? "next");
        }

        return true;
    }

    public async Task<bool> SetGoalPlanAsync(string goalType, string planSteps)
    {
        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is null || CurrentObjectId is null)
            return false;

        var goal = (await memorySystem.Goals.GetAllAsync(CurrentObjectId))
            .FirstOrDefault(g => string.Equals(g.GoalType, goalType, StringComparison.OrdinalIgnoreCase));

        if (goal is null)
            return false;

        var plan = GoalPlan.FromSteps(planSteps);
        var saved = await memorySystem.Goals.ModifyParamsAsync(
            CurrentObjectId, goal.GoalType, current => plan.ToParams(current));
        if (saved is null)
            return false;

        _internalWorld.LlmDebugger?.LogGoalChange(CurrentObjectId, "plan_set_template", goal.GoalType, $"{plan.Steps.Count} steps");

        return true;
    }

    // Need/drive methods

    public async Task<bool> SetNeedAsync(string needType, int level = NeedLevel.Secondary, string status = "active")
    {
        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is null || CurrentObjectId is null)
            return false;

        var need = new NpcNeed(
            NpcId: CurrentObjectId,
            NeedType: needType,
            Level: Math.Clamp(level, NeedLevel.Min, NeedLevel.Max),
            Params: System.Text.Json.JsonElement.Parse("{}"),
            Status: status,
            UpdatedAt: DateTimeOffset.UtcNow);

        await memorySystem.Needs.UpsertAsync(need);
        return true;
    }

    public async Task<bool> ClearNeedAsync(string needType)
    {
        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is null || CurrentObjectId is null)
            return false;

        await memorySystem.Needs.ClearAsync(CurrentObjectId, needType);
        return true;
    }

    public async Task<IReadOnlyList<NpcNeed>> GetAllNeedsAsync()
    {
        var memorySystem = _internalWorld.MemorySystem;
        if (memorySystem is null || CurrentObjectId is null)
            return Array.Empty<NpcNeed>();

        return await memorySystem.Needs.GetAllAsync(CurrentObjectId);
    }

    public void LogDebug(string message)
    {
        _internalWorld.LlmDebugger?.Log(message);
    }

    public void Trace(string category, string message)
    {
        if (CurrentObjectId is null)
            return;

        // Only emit if this NPC is being traced
        if (!_internalWorld.NpcTracer.IsTraced(CurrentObjectId))
            return;

        _internalWorld.NpcTracer.Emit(CurrentObjectId, category, message, _internalWorld.Sessions);
    }
}
