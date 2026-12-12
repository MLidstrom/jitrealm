using System.Text.Json;

namespace JitRealm.Mud.AI;

public interface INpcGoalStore
{
    /// <summary>
    /// Upsert a goal. If a goal with the same NpcId and GoalType exists, it is updated.
    /// </summary>
    Task UpsertAsync(NpcGoal goal, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the highest priority (lowest importance number) goal for an NPC.
    /// </summary>
    Task<NpcGoal?> GetAsync(string npcId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get all goals for an NPC, ordered by importance (lowest first = highest priority).
    /// </summary>
    Task<IReadOnlyList<NpcGoal>> GetAllAsync(string npcId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Update just the params (plan data) for a specific goal.
    /// </summary>
    Task UpdateParamsAsync(string npcId, string goalType, JsonElement newParams, CancellationToken cancellationToken = default);

    /// <summary>
    /// Change a goal's params in one step, so that two changes to the same goal cannot overwrite
    /// each other: <paramref name="modify"/> is given the params as they are now and returns the new
    /// ones, or null to leave them. Returns the params after the call, or null if the goal does not
    /// exist or nothing was changed.
    /// </summary>
    Task<JsonElement?> ModifyParamsAsync(string npcId, string goalType, Func<JsonElement, JsonElement?> modify, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clear a specific goal type for an NPC.
    /// </summary>
    Task ClearAsync(string npcId, string goalType, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clear all goals for an NPC.
    /// Note: "survive" is treated as a drive (not a persisted goal) and is not required for gameplay.
    /// </summary>
    Task ClearAllAsync(string npcId, bool preserveSurvival = true, CancellationToken cancellationToken = default);
}

/// <summary>
/// Represents an NPC goal with priority (importance).
/// Lower importance = higher priority.
/// </summary>
public sealed record NpcGoal(
    string NpcId,
    string GoalType,
    string? TargetPlayer,
    JsonElement Params,
    string Status,
    int Importance,  // 1 (highest priority) to 100; see GoalImportance
    DateTimeOffset UpdatedAt);

/// <summary>
/// Well-known goal importance levels.
/// </summary>
public static class GoalImportance
{
    public const int Combat = 5;        // Active combat situations
    public const int Urgent = 10;       // Urgent tasks
    public const int Default = 50;      // Normal priority
    public const int Background = 100;  // Low priority background tasks

    /// <summary>The range the database accepts.</summary>
    public const int Min = 1;
    public const int Max = 100;
}

/// <summary>
/// Interface for NPCs that have a default goal defined in their source code.
/// The goal is set when the NPC is first loaded (if no goal already exists).
/// </summary>
public interface IHasDefaultGoal
{
    /// <summary>
    /// The default goal type for this NPC (e.g., "sell_items", "guard_area", "help_customers").
    /// Return null to have no default goal.
    /// </summary>
    string? DefaultGoalType { get; }

    /// <summary>
    /// Optional target player for the default goal.
    /// </summary>
    string? DefaultGoalTarget => null;

    /// <summary>
    /// Optional JSON parameters for the default goal.
    /// </summary>
    string DefaultGoalParams => "{}";

    /// <summary>
    /// Importance of the default goal. Lower = higher priority.
    /// Default is 50 (normal priority). Use GoalImportance constants.
    /// </summary>
    int DefaultGoalImportance => GoalImportance.Default;

    /// <summary>
    /// Optional suggested plan template for the default goal.
    /// When the NPC has no plan, this template is shown as a suggestion.
    /// Format: pipe-separated steps (e.g., "greet customer|show wares|negotiate|complete sale").
    /// Return null or empty to not suggest a template.
    /// </summary>
    string? DefaultPlanTemplate => null;
}


