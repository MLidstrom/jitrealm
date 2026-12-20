using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>Queueing and reacting to room events with the LLM.</summary>
public abstract partial class LivingBase
{
    /// <summary>
    /// What happens in the room, in this living's own words ("You smile.", "Mats smiles."). Override
    /// to take note of it; return at once, and never wait for a model here.
    /// </summary>
    public virtual void Perceive(Perception perception, IMudContext ctx)
    {
        // A player who turns to us, by what they do or say, gives us their attention
        if (!perception.IsOwn && ctx.World.GetObject<IPlayer>(perception.ActorId ?? "") is not null &&
            (perception.IsAimedAtMe ||
             (perception.Event is { Type: RoomEventType.Speech or RoomEventType.Emote } heardNow && IsEventDirectedAtNpc(heardNow, ctx))))
            NoteAttention(ctx);

        if (perception.Event is { } heard && !perception.IsOwn && this is IRoomObserver observer)
            _ = TakeInAsync(observer, heard, ctx);
    }

    // Perceive must return at once; what follows runs on the game loop when it can
    private static async Task TakeInAsync(IRoomObserver observer, RoomEvent heard, IMudContext ctx)
    {
        try
        {
            await observer.OnRoomEventAsync(heard, ctx);
        }
        catch (Exception ex)
        {
            WorldLog.Debug(ex, $"{ctx.CurrentObjectId} failed to take in {heard.Description}");
        }
    }

    /// <summary>
    /// Whether there's a pending LLM event to process.
    /// Useful for subclasses to check before/after base.Heartbeat().
    /// </summary>
    protected bool HasPendingLlmEvent => _pendingLlmEvent is not null;

    /// <summary>
    /// Queue an LLM event for heartbeat processing.
    /// Call this from OnRoomEventAsync in ILlmNpc implementations.
    /// </summary>
    /// <param name="event">The room event to queue.</param>
    /// <param name="ctx">The MUD context.</param>
    /// <returns>A task that completes when the event is queued.</returns>
    protected async Task QueueLlmEvent(RoomEvent @event, IMudContext ctx)
    {
        // Don't respond if dead
        if (!IsAlive) return;

        // Don't respond if LLM is disabled
        if (!ctx.IsLlmEnabled) return;

        // Don't react to own actions
        if (@event.ActorId == ctx.CurrentObjectId) return;

        // Clear engagement when someone leaves the room
        if (@event.Type == RoomEventType.Departure)
        {
            DisengageFrom(@event.ActorName);
            // Still process the event so NPC might react (e.g., "waves goodbye")
        }

        // Check if this event is directed at us (speech, combat target, given item, etc.)
        var isDirectedAtUs = IsEventDirectedAtNpc(@event, ctx);

        // Arrivals are semi-directed (greetings)
        var isArrival = @event.Type == RoomEventType.Arrival;

        // Mark event with priority info for heartbeat processing
        // Directed events and arrivals get priority processing with shorter cooldowns
        var priority = isDirectedAtUs ? EventPriority.Directed
                     : isArrival ? EventPriority.Arrival
                     : EventPriority.Normal;

        // Something a player does that is not aimed at us may still catch our attention, now and then
        var fromPlayerActor = ctx.World.GetObject<IPlayer>(@event.ActorId) is not null;
        if (isDirectedAtUs && fromPlayerActor && @event.Type is RoomEventType.Speech or RoomEventType.Emote)
            NoteAttention(ctx);
        if (priority == EventPriority.Normal && fromPlayerActor && CatchesAttention(@event))
        {
            priority = EventPriority.Arrival; // answered like a greeting: only with someone there, at most one a while
            _lastAmbientReactionTime = GameNow;
        }

        // NPCs answering each other would otherwise never stop
        var fromPlayer = ctx.World.GetObject<IPlayer>(@event.ActorId) is not null;
        if (fromPlayer)
            _repliesToNpcs = 0;
        else if (HasTalkedEnoughWithNpcs())
            return;

        if (fromPlayer && priority == EventPriority.Directed)
        {
            _lastPlayerConversationTime = GameNow;
            _playerConversationCount++;
        }

        // Only one event is queued. A less important one, such as another NPC's emote,
        // must not replace a question that is still waiting for its answer.
        var rank = (int)priority * 2 + (fromPlayer ? 1 : 0);
        var pendingRank = (int)_pendingEventPriority * 2 + (_pendingEventFromPlayer ? 1 : 0);
        if (_pendingLlmEvent is not null && rank < pendingRank)
            return;

        // Heartbeat will check cooldown based on priority
        _pendingLlmEvent = @event;
        _pendingEventPriority = priority;
        _pendingEventFromPlayer = fromPlayer;
    }

    // The NPC is not busy with the actor, rolls the dice and has not reacted to something lately
    private bool CatchesAttention(RoomEvent @event)
    {
        if (AmbientReactionChance <= 0 || @event.Type is RoomEventType.Departure or RoomEventType.Speech)
            return false;
        if ((GameNow - _lastAmbientReactionTime).TotalSeconds < AmbientReactionCooldownSeconds)
            return false;

        if (Random.Shared.NextDouble() >= AmbientReactionChance)
            return false;

        WorldLog.Note($"AMBIENT: {Id} noticed {@event.ActorName}: {@event.Message}");
        return true;
    }

    private bool HasTalkedEnoughWithNpcs()
    {
        // A quiet spell starts the count over
        if ((GameNow - _lastReplyToNpcTime).TotalSeconds >= NpcReplyResetSeconds)
            _repliesToNpcs = 0;

        return _repliesToNpcs >= MaxRepliesToNpcs;
    }

    /// <summary>
    /// Priority levels for queued LLM events.
    /// </summary>
    private enum EventPriority
    {
        Normal,     // General events - use LlmCooldownSeconds
        Arrival,    // Player arrivals - use 1.0 second cooldown
        Directed    // Direct speech/combat - use SpeechCooldownSeconds
    }

    /// <summary>
    /// Priority of the pending LLM event.
    /// </summary>
    [KeepOnReload] private EventPriority _pendingEventPriority = EventPriority.Normal;

    [KeepOnReload] private bool _pendingEventFromPlayer;

    /// <summary>
    /// Check if a room event is directed at this NPC (speech, combat, item given, etc.)
    /// These events warrant immediate response with shorter cooldown.
    /// </summary>
    private bool IsEventDirectedAtNpc(RoomEvent @event, IMudContext ctx)
    {
        // Speech: check for 1:1 conversation, direct address, OR active engagement
        if (@event.Type == RoomEventType.Speech)
        {
            // "tell Lily ...": meant for one person, so it is answered by that one and by nobody else
            if (!string.IsNullOrEmpty(@event.TargetId))
                return @event.TargetId == ctx.CurrentObjectId;

            // 1:1 conversation: only NPC and speaker in room - treat as directed
            if (IsAloneWithSpeaker(@event.ActorId, ctx))
                return true;

            // Direct address: message contains our name or alias
            if (IsSpeechDirectlyAddressed(@event.Message))
                return true;

            // A relative who calls us father, mother, daughter...
            if (IsAddressedAsRelative(@event, ctx))
                return true;

            // Naming someone else in the room means the question is for them, not for us
            if (IsSpeechAddressedToAnother(@event, ctx))
                return false;

            // Active engagement: we're in conversation with this speaker
            if (IsEngagedWith(@event.ActorName))
                return true;

            // Otherwise this is ambient chatter - queue for heartbeat (rare reaction)
            return false;
        }

        // Check if we're the target of the event
        if (!string.IsNullOrEmpty(@event.Target))
        {
            var myId = ctx.CurrentObjectId ?? "";
            var myName = Name.ToLowerInvariant();
            var target = @event.Target.ToLowerInvariant();

            // Direct ID match or name match
            if (target.Contains(myName) || myId.Equals(@event.Target, StringComparison.OrdinalIgnoreCase))
                return true;

            // Check if target matches any of our aliases (e.g., "barnaby" for shopkeeper)
            foreach (var alias in Aliases)
            {
                if (target.Contains(alias.ToLowerInvariant()))
                    return true;
            }
        }

        // Combat, deaths and gifts are noteworthy to everyone who sees them
        if (@event.Type == RoomEventType.Combat || @event.Type == RoomEventType.ItemGiven || @event.Type == RoomEventType.Death)
        {
            // Already checked Target above, but these event types are inherently directed
            return true;
        }

        return false;
    }

    /// <summary>
    /// Get the reaction instructions for the LLM prompt.
    /// Override to provide character-specific instructions.
    /// </summary>
    /// <param name="event">The event to react to.</param>
    /// <returns>Instructions for how the NPC should react.</returns>
    protected virtual string GetLlmReactionInstructions(RoomEvent @event)
    {
        // When someone speaks TO us, we MUST respond with speech
        if (@event.Type == RoomEventType.Speech && this is ILlmNpc npc && npc.Capabilities.HasFlag(NpcCapabilities.CanSpeak))
        {
            var hasItems = npc.Capabilities.HasFlag(NpcCapabilities.CanManipulateItems);
            var speechContent = @event.Message ?? "";

            // Detect if this is a question
            var isQuestion = LooksLikeQuestion(speechContent);

            if (isQuestion)
            {
                var itemNote = hasItems
                    ? " If they ask for an item, include [cmd:give <item> to player]."
                    : "";
                return $"QUESTION ASKED: \"{speechContent}\" — ANSWER THIS QUESTION DIRECTLY in speech (quotes). " +
                       $"Do NOT give a generic greeting. Respond to the specific question.{itemNote}";
            }

            if (hasItems)
            {
                return $"They said: \"{speechContent}\". Reply with SPEECH in quotes. Respond to what they said. " +
                       "If asking for an item, use [cmd:give <item> to player].";
            }
            return $"They said: \"{speechContent}\". Reply with SPEECH in quotes. Respond to what they said, not with a generic greeting.";
        }

        // When someone gives us an item, we might want to give it back or react
        if (@event.Type == RoomEventType.ItemGiven && this is ILlmNpc itemNpc && itemNpc.Capabilities.HasFlag(NpcCapabilities.CanManipulateItems))
        {
            return $"Someone gave you an item ({@event.Message}). You now have it in your inventory. " +
                   $"If you want to give it back or give them something else, you MUST use [cmd:give <item> to player]. " +
                   $"Emotes like *hands back the item* do NOT actually transfer items! " +
                   $"Reply with speech and optionally a command.";
        }

        // Someone does something to us (an emote that names us): ignoring it would be rude
        if (@event.Type == RoomEventType.Emote && !string.IsNullOrEmpty(@event.Target))
        {
            return $"{@event.Description} This is done TO YOU. You MUST react to it, in character, with exactly ONE short emote " +
                   "wrapped in asterisks (e.g. *blushes and looks away*), and you may add one short spoken line in quotes. " +
                   "Do not answer with no reaction.";
        }

        // For other events, allow emotes or no reaction
        return $"React to this event as {Name}. Respond with exactly ONE short emote wrapped in asterisks (e.g. *looks up*). You may choose not to react at all.";
    }

    /// <summary>
    /// Process any pending LLM event during heartbeat.
    /// Called automatically if this class implements ILlmNpc.
    /// </summary>
    protected virtual async void ProcessPendingLlmEvent(IMudContext ctx)
    {
        try
        {
            await ProcessPendingLlmEventAsync(ctx);
        }
        catch (Exception ex)
        {
            WorldLog.Error(ex, $"Event processing failed for {ctx.CurrentObjectId}");
        }
    }

    private async Task ProcessPendingLlmEventAsync(IMudContext ctx)
    {
        // Only process if we implement ILlmNpc
        if (this is not ILlmNpc) return;
        if (_pendingLlmEvent is null) return;
        if (!IsAlive) return;
        if (!ctx.IsLlmEnabled)
        {
            // Don't answer something stale once the LLM is available again
            _pendingLlmEvent = null;
            return;
        }

        // Keep the event for a later heartbeat while an earlier one is being answered
        if (_isProcessingLlm) return;

        var isDirected = _pendingEventPriority == EventPriority.Directed;
        var isArrival = _pendingEventPriority == EventPriority.Arrival;

        // ONLY respond to direct interactions (speech to us, items given, etc.)
        // Skip all ambient/non-directed events - NPCs don't randomly react to chatter
        if (!isDirected)
        {
            // Arrivals get a greeting only if we're not alone
            if (isArrival && !IsAloneInRoom(ctx))
            {
                // Allow arrival greetings with cooldown
                var timeSinceLastResponse = (GameNow - _lastLlmResponseTime).TotalSeconds;
                if (SpeechCooldownSeconds > 0 && timeSinceLastResponse < SpeechCooldownSeconds)
                {
                    return;
                }

                // A player who has not turned to us gets one greeting, no more (plan_npc_attention)
                if (_pendingEventFromPlayer && !TakeInitiative(ctx))
                {
                    _pendingLlmEvent = null;
                    _pendingEventPriority = EventPriority.Normal;
                    return;
                }
                // Fall through to process the arrival
            }
            else
            {
                // Discard all other non-directed events
                _pendingLlmEvent = null;
                _pendingEventPriority = EventPriority.Normal;
                return;
            }
        }

        // Directed events always process (short speech cooldown only)
        if (isDirected)
        {
            var timeSinceLastResponse = (GameNow - _lastLlmResponseTime).TotalSeconds;
            if (SpeechCooldownSeconds > 0 && timeSinceLastResponse < SpeechCooldownSeconds)
            {
                return;
            }
        }

        var eventToProcess = _pendingLlmEvent;
        _pendingLlmEvent = null;
        _pendingEventPriority = EventPriority.Normal;

        await ProcessLlmEventNow(eventToProcess, ctx);
    }

    private static readonly string[] NoReactionAnswers =
    {
        "no reaction", "no response", "no reply", "nothing", "does nothing", "ignores", "ignores it",
        "ignores them", "doesn't react", "does not react", "doesn't respond", "does not respond"
    };

    /// <summary>
    /// Whether the whole answer only says that the NPC does not react. A reply that merely
    /// contains such a word ("everyone ignores him") is a real reply.
    /// </summary>
    public static bool IsNoReaction(string response)
    {
        var words = Regex.Replace(response.ToLowerInvariant(), @"[^\p{L}' ]", " ");
        words = Regex.Replace(words, @"\s+", " ").Trim();
        return words.Length == 0 || NoReactionAnswers.Contains(words) || words.StartsWith("no reaction");
    }

    /// <summary>
    /// Check if this NPC is alone in the room (no other livings present).
    /// </summary>
    private bool IsAloneInRoom(IMudContext ctx)
    {
        var myId = ctx.CurrentObjectId;
        if (myId is null) return true;

        var roomId = ctx.World.GetObjectLocation(myId);
        if (roomId is null) return true;

        var contents = ctx.World.GetRoomContents(roomId);
        foreach (var objId in contents)
        {
            if (objId == myId) continue; // Skip self

            // Check if it's a living (player or NPC)
            var obj = ctx.World.GetObject<ILiving>(objId);
            if (obj is not null && obj.IsAlive)
            {
                return false; // Found another living
            }
        }

        return true; // No other livings found
    }

    /// <summary>
    /// Process an LLM event immediately (used for speech and heartbeat processing).
    /// </summary>
    private async Task ProcessLlmEventNow(RoomEvent eventToProcess, IMudContext ctx)
    {
        if (this is not ILlmNpc llmNpc) return;
        if (_isProcessingLlm) return;

        // One player cannot keep the model busy
        if (!ctx.TryUseLlmReply(eventToProcess.ActorId))
        {
            ctx.Trace(TraceCategory.Event, $"IGNORED {eventToProcess.ActorName}: too many replies this minute");
            return;
        }

        _isProcessingLlm = true;
        try
        {
            // Build full environmental context (pass 'this' as ILiving)
            var memoryQuery = $"{eventToProcess.Description}\n{eventToProcess.Message}".Trim();
            var npcContext = await ctx.BuildNpcContextAsync(
                this,
                focalPlayerName: eventToProcess.ActorName,
                memoryQueryText: memoryQuery);
            var environmentDesc = npcContext.BuildEnvironmentDescription();
            var actionInstructions = npcContext.BuildActionInstructions();
            var reactionInstructions = GetLlmReactionInstructions(eventToProcess);

            var userPrompt = $"{environmentDesc}\n\n{actionInstructions}\n\n[Event: {eventToProcess.Description}]\n\n{reactionInstructions}";

            ctx.Trace(TraceCategory.Event, $"REACTING to: {eventToProcess.Description}");
            var response = await ctx.LlmCompleteAsync(llmNpc.SystemPrompt, userPrompt);

            if (!string.IsNullOrEmpty(response))
            {
                // The NPC may decide not to react, but only an answer that says just that counts
                if (IsNoReaction(response))
                {
                    ctx.Trace(TraceCategory.Event, "IGNORED event (no reaction)");
                    return;
                }

                ctx.Trace(TraceCategory.Llm, $"RESPONSE: {response.Replace("\n", " ").Substring(0, Math.Min(100, response.Length))}...");

                // Update cooldown timestamp
                _lastLlmResponseTime = GameNow;

                if (ctx.World.GetObject<IPlayer>(eventToProcess.ActorId) is null)
                {
                    _repliesToNpcs++;
                    _lastReplyToNpcTime = GameNow;
                }
                else
                {
                    // Pause wandering after interaction with a player
                    _lastInteractionTime = GameNow;
                }

                // Engage with the speaker for follow-up conversation
                EngageWith(eventToProcess.ActorName);

                // Something done to us that we reacted to is remembered
                if (eventToProcess.Type == RoomEventType.Emote && IsEventDirectedAtNpc(eventToProcess, ctx))
                    ctx.RememberInteraction(eventToProcess);

                // Parse and execute the response, passing the event actor as interactor
                await ctx.ExecuteLlmResponseAsync(response,
                    canSpeak: llmNpc.Capabilities.HasFlag(NpcCapabilities.CanSpeak),
                    canEmote: llmNpc.Capabilities.HasFlag(NpcCapabilities.CanEmote),
                    interactorId: eventToProcess.ActorId);
            }
        }
        catch (Exception ex)
        {
            // Best-effort: logged at Debug so a missing store or LLM does not flood the console
            WorldLog.Debug(ex, $"LLM event reaction failed for {ctx.CurrentObjectId}");
        }
        finally
        {
            _isProcessingLlm = false;
        }
    }
}
