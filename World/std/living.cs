using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>
/// Base class for all living beings (players, NPCs, monsters).
/// Manages HP via IStateStore for persistence across reloads.
/// Provides natural regeneration via heartbeat.
/// If the subclass implements ILlmNpc, automatic LLM event processing is provided.
/// </summary>
public abstract partial class LivingBase : MudObjectBase, ILiving, IOnLoad, IHeartbeat
{
    /// <summary>
    /// Pending LLM event to process on next heartbeat.
    /// Only one event is queued at a time to prevent spam.
    /// </summary>
    [KeepOnReload] private RoomEvent? _pendingLlmEvent;

    /// <summary>
    /// Timestamp of last LLM response to prevent spam.
    /// </summary>
    [KeepOnReload] private DateTime _lastLlmResponseTime = DateTime.MinValue;

    /// <summary>
    /// Timestamp of last autonomous goal "think" tick to prevent background spam.
    /// </summary>
    [KeepOnReload] private DateTime _lastGoalThinkTime = DateTime.MinValue;

    /// <summary>
    /// Whether we're currently processing an LLM request (prevent concurrent calls).
    /// </summary>
    private bool _isProcessingLlm;

    /// <summary>
    /// Engagement tracking - maps a stable player identifier (account/name) to last interaction timestamp.
    /// Engaged players get immediate responses without needing to say the NPC's name.
    /// </summary>
    [KeepOnReload] private Dictionary<string, DateTime> _engagedWith = new();

    /// <summary>
    /// Timestamp of last direct interaction with any player.
    /// Used to pause wandering for a configurable duration after interaction.
    /// </summary>
    [KeepOnReload] private DateTime _lastInteractionTime = DateTime.MinValue;

    /// <summary>
    /// Next time the NPC can perform an ambient (non-directed) action.
    /// Randomized within AmbientCooldownRange when an ambient action is taken.
    /// </summary>
    [KeepOnReload] private DateTime _nextAmbientActionTime = DateTime.MinValue;

    /// <summary>
    /// Replies to other NPCs since a player last did something nearby.
    /// </summary>
    [KeepOnReload] private int _repliesToNpcs;

    [KeepOnReload] private DateTime _lastReplyToNpcTime = DateTime.MinValue;

    /// <summary>
    /// When a player last addressed this NPC, and how many times it has happened.
    /// Autonomous goal pursuit gives way to the conversation.
    /// </summary>
    [KeepOnReload] private DateTime _lastPlayerConversationTime = DateTime.MinValue;

    [KeepOnReload] private int _playerConversationCount;

    /// <summary>
    /// Cached context for property access.
    /// Set during OnLoad.
    /// </summary>
    protected IMudContext? Ctx { get; private set; }

    /// <summary>
    /// The current time from the game's clock (UTC), for cooldowns and pauses.
    /// Falls back to the system clock before the first hook has run.
    /// </summary>
    protected DateTime GameNow => Ctx?.World.Now.UtcDateTime ?? DateTime.UtcNow;

    /// <summary>
    /// Current hit points. Stored in IStateStore for persistence.
    /// </summary>
    public int HP => Ctx?.State.Get<int>("hp") ?? 0;

    /// <summary>
    /// Maximum hit points. Override in derived classes.
    /// </summary>
    public virtual int MaxHP => 100;

    /// <summary>
    /// Detailed description shown when examining this living being.
    /// Can be overridden via state store with "description" key, or override in derived classes.
    /// </summary>
    public override string Description => GetDescription();

    /// <summary>
    /// Get the description, checking state store for override first.
    /// </summary>
    protected virtual string GetDescription()
    {
        // Check for state override first
        var stateDesc = Ctx?.State.Get<string>("description");
        if (!string.IsNullOrEmpty(stateDesc))
            return stateDesc;

        // Return default or class-defined description
        return GetDefaultDescription();
    }

    /// <summary>
    /// Default description when not overridden in state.
    /// Override this in derived classes instead of Description.
    /// </summary>
    protected virtual string GetDefaultDescription() => $"You see {Name}.";

    /// <summary>
    /// Whether this living is alive (HP > 0).
    /// </summary>
    public bool IsAlive => HP > 0;

    /// <summary>
    /// Heartbeat interval for regeneration.
    /// Override to customize regeneration rate.
    /// </summary>
    public virtual TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(1);

    /// <summary>
    /// Amount healed per heartbeat tick. Override to customize.
    /// </summary>
    protected virtual int RegenAmount => 1;

    /// <summary>
    /// Chance to wander each heartbeat (0-100). Set > 0 to enable wandering.
    /// Default is 0 (no wandering).
    /// </summary>
    public virtual int WanderChance => 0;

    /// <summary>
    /// How long (seconds) to pause wandering after direct player interaction.
    /// Prevents NPCs from wandering away during conversation.
    /// Default is 300 seconds (5 minutes).
    /// </summary>
    protected virtual double WanderPauseAfterInteractionSeconds => 300.0;

    /// <summary>
    /// Alternative names players can use to reference this living being.
    /// Override in derived classes to provide character names, roles, etc.
    /// Default returns the Name property as the only alias.
    /// </summary>
    public virtual IReadOnlyList<string> Aliases => new[] { Name };

    /// <summary>
    /// Brief description shown in room listings.
    /// Example: "a shopkeeper", "the goblin"
    /// Override to customize. Default adds "a" or "an" article to Name.
    /// </summary>
    public virtual string ShortDescription => AddArticle(Name);

    /// <summary>
    /// Add an indefinite article ("a" or "an") to a word.
    /// </summary>
    private static string AddArticle(string word)
    {
        if (string.IsNullOrEmpty(word))
            return word;

        // Use "an" before vowel sounds
        var first = char.ToLowerInvariant(word[0]);
        var article = first is 'a' or 'e' or 'i' or 'o' or 'u' ? "an" : "a";
        return $"{article} {word}";
    }

    /// <summary>
    /// Minimum time between LLM responses for non-speech events (in seconds).
    /// Override to customize. Default is 0 (no artificial delay - LLM latency is sufficient).
    /// </summary>
    protected virtual double LlmCooldownSeconds => 0;

    /// <summary>
    /// Minimum time between speech responses (in seconds).
    /// Override to customize. Default is 0 (no artificial delay - LLM latency is sufficient).
    /// </summary>
    protected virtual double SpeechCooldownSeconds => 0;

    /// <summary>
    /// Minimum time between ambient (non-directed) actions in seconds.
    /// This is used when the NPC is not directly interacted with.
    /// Override to customize. Default is 60-300 seconds (1-5 minutes, randomized).
    /// </summary>
    protected virtual (double Min, double Max) AmbientCooldownRange => (60.0, 300.0);

    /// <summary>
    /// How long engagement lasts without interaction (seconds).
    /// Override to customize per-NPC. Default is 60 seconds.
    /// </summary>
    protected virtual double EngagementTimeoutSeconds => 60.0;

    /// <summary>
    /// How many times in a row this NPC answers other NPCs before it ignores them.
    /// A player doing something nearby starts the count over.
    /// </summary>
    protected virtual int MaxRepliesToNpcs => 3;

    /// <summary>
    /// How long (seconds) without answering another NPC before the count starts over.
    /// </summary>
    protected virtual double NpcReplyResetSeconds => 120.0;

    /// <summary>
    /// Enable autonomous goal pursuit (background "think" ticks).
    /// This is separate from reacting to room events.
    /// </summary>
    protected virtual bool AutonomousGoalPursuitEnabled => true;

    /// <summary>
    /// How often (seconds) this NPC may take an autonomous goal step when idle.
    /// Keep this relatively slow for scalability.
    /// </summary>
    protected virtual double GoalThinkIntervalSeconds => 10.0;

    /// <summary>
    /// The chance (0-1) that this NPC reacts to something a player does in the room that is not
    /// aimed at it: eating, looking at something, an emote, picking something up.
    /// 0 turns it off.
    /// </summary>
    protected virtual double AmbientReactionChance => 0.2;

    /// <summary>
    /// Least time (seconds) between two such reactions, so a busy room does not run up LLM calls.
    /// </summary>
    protected virtual double AmbientReactionCooldownSeconds => 30.0;

    [KeepOnReload] private DateTime _lastAmbientReactionTime = DateTime.MinValue;

    /// <summary>
    /// How long (seconds) goal pursuit waits after a player addressed this NPC,
    /// unless the NPC is hurt.
    /// </summary>
    protected virtual double GoalPauseAfterConversationSeconds => 30.0;

    /// <summary>
    /// The direction this living last came from.
    /// Used to avoid immediately returning to the previous room.
    /// </summary>
    protected string? LastCameFrom => Ctx?.State.Get<string>("last_came_from");

    /// <summary>
    /// Set the direction this living came from (for wander logic).
    /// </summary>
    protected void SetLastCameFrom(string? direction, IMudContext ctx)
    {
        if (direction is not null)
            ctx.State.Set("last_came_from", direction);
        else if (ctx.State.Has("last_came_from"))
            ctx.State.Remove("last_came_from");
    }

    /// <summary>
    /// Map of directions to their opposites for wander logic.
    /// </summary>
    private static readonly Dictionary<string, string> OppositeDirections = new(StringComparer.OrdinalIgnoreCase)
    {
        ["north"] = "south",
        ["south"] = "north",
        ["east"] = "west",
        ["west"] = "east",
        ["up"] = "down",
        ["down"] = "up",
        ["northeast"] = "southwest",
        ["northwest"] = "southeast",
        ["southeast"] = "northwest",
        ["southwest"] = "northeast",
        ["n"] = "s",
        ["s"] = "n",
        ["e"] = "w",
        ["w"] = "e",
        ["ne"] = "sw",
        ["nw"] = "se",
        ["se"] = "nw",
        ["sw"] = "ne",
        ["u"] = "d",
        ["d"] = "u"
    };

    /// <summary>
    /// Get the opposite direction for wander logic.
    /// </summary>
    protected static string? GetOppositeDirection(string direction)
    {
        return OppositeDirections.TryGetValue(direction, out var opposite) ? opposite : null;
    }

    /// <summary>
    /// Called when the living is loaded or created.
    /// Initializes HP if not already set.
    /// </summary>
    public virtual void OnLoad(IMudContext ctx)
    {
        Ctx = ctx;

        // Initialize HP if not set (new instance)
        if (!HasStateKey(ctx, "hp"))
        {
            ctx.State.Set("hp", MaxHP);
        }

        // Apply survival goal and any default goals
        ApplyDefaultNeedsIfNeeded(ctx);
        ApplyDefaultGoalsIfNeeded(ctx);
    }

    /// <summary>
    /// For NPC code that runs in an async void method, where an exception would end the server
    /// process: log it and carry on. World scripts cannot use the logging API themselves.
    /// </summary>
    protected static void LogNpcProblem(string what, Exception ex) =>
        WorldLog.Debug(ex, what);

    /// <summary>
    /// Apply default needs/drives (all living entities).
    /// Survive is always level 1. Additional needs from IHasDefaultNeeds are also applied.
    /// </summary>
    private async void ApplyDefaultNeedsIfNeeded(IMudContext ctx)
    {
        try
        {
            // Ensure survive need exists at level 1 (all living entities).
            await ctx.SetNeedAsync("survive", level: NeedLevel.Survival, status: "active");

            // Apply additional needs from IHasDefaultNeeds if implemented
            if (this is IHasDefaultNeeds hasNeeds)
            {
                // Get existing needs to check what's already set
                var existingNeeds = await ctx.GetAllNeedsAsync();
                var existingTypes = new HashSet<string>(existingNeeds.Select(n => n.NeedType), StringComparer.OrdinalIgnoreCase);

                foreach (var (needType, level) in hasNeeds.DefaultNeeds)
                {
                    // Skip survive (already handled above) and skip if already exists
                    if (string.Equals(needType, "survive", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!existingTypes.Contains(needType))
                    {
                        await ctx.SetNeedAsync(needType, level, "active");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // Best-effort: logged at Debug so a missing store or LLM does not flood the console
            WorldLog.Debug(ex, "Applying default needs failed");
        }
    }

    /// <summary>
    /// Apply default goals from IHasDefaultGoal.
    /// Note: "survive" is a drive (always-on priority), not a persisted goal.
    /// </summary>
    private async void ApplyDefaultGoalsIfNeeded(IMudContext ctx)
    {
        var myId = ctx.CurrentObjectId;
        if (string.IsNullOrEmpty(myId))
            return;

        try
        {
            // Get existing goals to avoid duplicates
            var existingGoals = await ctx.GetAllGoalsAsync();
            var existingTypes = new HashSet<string>(existingGoals.Select(g => g.GoalType));

            // Apply default goal from IHasDefaultGoal if not present
            if (this is IHasDefaultGoal hasDefault &&
                !string.IsNullOrWhiteSpace(hasDefault.DefaultGoalType) &&
                !existingTypes.Contains(hasDefault.DefaultGoalType))
            {
                await ctx.SetGoalAsync(
                    hasDefault.DefaultGoalType,
                    hasDefault.DefaultGoalTarget,
                    "active",
                    hasDefault.DefaultGoalImportance);
            }
        }
        catch (Exception ex)
        {
            // Best-effort: logged at Debug so a missing store or LLM does not flood the console
            WorldLog.Debug(ex, "Applying default goals failed");
        }
    }

    /// <summary>
    /// Called periodically for regeneration and other timed effects.
    /// Also processes pending LLM events for NPCs implementing ILlmNpc.
    /// </summary>
    public virtual void Heartbeat(IMudContext ctx)
    {
        Ctx = ctx;

        // Natural regeneration: heal if alive and not at max HP
        if (IsAlive && HP < MaxHP)
        {
            var healAmount = Math.Min(RegenAmount, MaxHP - HP);
            HealInternal(healAmount, ctx);
        }

        // Process pending LLM event (if this NPC implements ILlmNpc)
        ProcessPendingLlmEvent(ctx);

        // Autonomous goal pursuit tick (best-effort, bounded)
        ProcessAutonomousGoalThink(ctx);

        // Try to wander if enabled
        TryWander(ctx);
    }

    /// <summary>
    /// Take damage from an attacker or environmental source.
    /// </summary>
    public virtual void TakeDamage(int amount, string? attackerId, IMudContext ctx)
    {
        Ctx = ctx;

        if (!IsAlive || amount <= 0)
            return;

        // Allow IOnDamage to modify the damage
        if (this is IOnDamage onDamage)
        {
            amount = onDamage.OnDamage(amount, attackerId, ctx);
        }

        // Apply damage
        var newHp = Math.Max(0, HP - amount);
        ctx.State.Set("hp", newHp);

        // Check for death
        if (newHp <= 0)
        {
            Die(attackerId, ctx);
        }
    }

    /// <summary>
    /// Heal this living by the specified amount.
    /// </summary>
    public virtual void Heal(int amount, IMudContext ctx)
    {
        Ctx = ctx;

        if (!IsAlive || amount <= 0)
            return;

        HealInternal(amount, ctx);
    }

    /// <summary>
    /// Internal healing logic, also called during regeneration.
    /// </summary>
    protected virtual void HealInternal(int amount, IMudContext ctx)
    {
        var newHp = Math.Min(MaxHP, HP + amount);
        ctx.State.Set("hp", newHp);

        // Notify via hook
        if (this is IOnHeal onHeal)
        {
            onHeal.OnHeal(amount, ctx);
        }
    }

    /// <summary>
    /// Called when HP reaches 0. Override to customize death behavior.
    /// </summary>
    public virtual void Die(string? killerId, IMudContext ctx)
    {
        Ctx = ctx;

        // Announce death
        ctx.Emote("collapses to the ground!");

        // Notify via hook
        if (this is IOnDeath onDeath)
        {
            onDeath.OnDeath(killerId, ctx);
        }
    }

    /// <summary>
    /// Fully restore HP to maximum.
    /// </summary>
    public virtual void FullHeal(IMudContext ctx)
    {
        Ctx = ctx;
        ctx.State.Set("hp", MaxHP);
    }

    /// <summary>
    /// Check if a state key exists.
    /// </summary>
    private static bool HasStateKey(IMudContext ctx, string key)
    {
        foreach (var k in ctx.State.Keys)
        {
            if (k == key) return true;
        }
        return false;
    }
}
