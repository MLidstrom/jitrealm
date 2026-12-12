using System.Text.Json;
using System.Text.Json.Nodes;

namespace JitRealm.Mud.AI;

/// <summary>
/// The one place that applies what an NPC's source code says about its needs and goal
/// (<see cref="IHasDefaultNeeds"/>, <see cref="IHasDefaultGoal"/>) to the database.
///
/// Rows are marked with a <c>source</c> in their params: <c>code</c> for what comes from the file,
/// <c>wizard</c> and <c>llm</c> for what a wizard or the model set, <c>need</c> for a goal derived
/// from a need. A sync follows the code (level, importance, target, removed entries) but only for
/// rows marked <c>code</c>; rows without a mark that match a default are taken over.
/// </summary>
public static class NpcDefaults
{
    public const string SourceKey = "source";
    public const string Code = "code";
    public const string Wizard = "wizard";
    public const string Llm = "llm";
    public const string Need = "need";

    private const string SyncedKey = "defaults_signature";

    public static string? GetSource(JsonElement p) =>
        p.ValueKind == JsonValueKind.Object && p.TryGetProperty(SourceKey, out var s) && s.ValueKind == JsonValueKind.String
            ? s.GetString()
            : null;

    /// <summary>The params with <c>source</c> set; every other key is kept.</summary>
    public static JsonElement WithSource(JsonElement p, string? source)
    {
        if (string.IsNullOrEmpty(source))
            return p.ValueKind == JsonValueKind.Object ? p : JsonElement.Parse("{}");

        var node = p.ValueKind == JsonValueKind.Object
            ? JsonNode.Parse(p.GetRawText())!.AsObject()
            : new JsonObject();
        node[SourceKey] = source;
        return JsonElement.Parse(node.ToJsonString());
    }

    /// <summary>What the code says, as text; a change in it is what makes a sync necessary.</summary>
    public static string Signature(object npc)
    {
        var parts = new List<string>();
        if (npc is IHasDefaultNeeds needs)
            parts.AddRange(needs.DefaultNeeds.OrderBy(n => n.NeedType, StringComparer.OrdinalIgnoreCase)
                .Select(n => $"n:{n.NeedType}={n.Level}"));
        if (npc is IHasDefaultGoal goal && !string.IsNullOrWhiteSpace(goal.DefaultGoalType))
            parts.Add($"g:{goal.DefaultGoalType}|{goal.DefaultGoalTarget}|{goal.DefaultGoalImportance}|{goal.DefaultPlanTemplate}");
        return string.Join(";", parts);
    }

    /// <summary>
    /// Bring the needs and the default goal of <paramref name="npc"/> in line with its code. Does
    /// nothing if the state says the same code was already applied. Returns false if it could not
    /// be done (no memory system), so the caller tries again later.
    /// </summary>
    public static async Task<bool> SyncAsync(string npcId, object npc, IStateStore state, NpcMemorySystem? memory, bool force = false)
    {
        if (memory is null)
            return false;

        // Players are not NPCs: they get no drives or goals in the database
        if (npc is IPlayer)
            return true;

        var signature = Signature(npc);
        if (!force && state.Get<string>(SyncedKey) == signature)
            return true;

        await SyncNeedsAsync(npcId, npc, memory);
        await SyncGoalAsync(npcId, npc, memory);

        state.Set(SyncedKey, signature);
        return true;
    }

    private static async Task SyncNeedsAsync(string npcId, object npc, NpcMemorySystem memory)
    {
        var wanted = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["survive"] = NeedLevel.Survival };
        if (npc is IHasDefaultNeeds hasNeeds)
            foreach (var (type, level) in hasNeeds.DefaultNeeds)
                if (!string.Equals(type, "survive", StringComparison.OrdinalIgnoreCase))
                    wanted[type] = Math.Clamp(level, NeedLevel.Min, NeedLevel.Max);

        var existing = await memory.Needs.GetAllAsync(npcId);

        foreach (var (type, level) in wanted)
        {
            var row = existing.FirstOrDefault(n => string.Equals(n.NeedType, type, StringComparison.OrdinalIgnoreCase));
            var source = row is null ? null : GetSource(row.Params);

            // Set by a wizard or the model: theirs
            if (row is not null && source is not null && source != Code)
                continue;

            if (row is not null && source == Code && row.Level == level &&
                string.Equals(row.Status, "active", StringComparison.OrdinalIgnoreCase))
                continue;

            await memory.Needs.UpsertAsync(new NpcNeed(
                npcId, row?.NeedType ?? type, level,
                WithSource(row?.Params ?? JsonElement.Parse("{}"), Code),
                "active", DateTimeOffset.UtcNow));
        }

        // A need that came from the code and is no longer there
        foreach (var row in existing)
            if (GetSource(row.Params) == Code && !wanted.ContainsKey(row.NeedType))
                await memory.Needs.ClearAsync(npcId, row.NeedType);
    }

    private static async Task SyncGoalAsync(string npcId, object npc, NpcMemorySystem memory)
    {
        var defaultType = (npc as IHasDefaultGoal)?.DefaultGoalType;
        if (string.IsNullOrWhiteSpace(defaultType))
            defaultType = null;

        var goals = await memory.Goals.GetAllAsync(npcId);

        // A goal that came from the code and is no longer the default
        foreach (var g in goals)
            if (GetSource(g.Params) == Code && !string.Equals(g.GoalType, defaultType, StringComparison.OrdinalIgnoreCase))
                await memory.Goals.ClearAsync(npcId, g.GoalType);

        if (defaultType is null)
            return;

        var row = goals.FirstOrDefault(g => string.Equals(g.GoalType, defaultType, StringComparison.OrdinalIgnoreCase));
        if (row is null)
        {
            await EnsureDefaultGoalAsync(npcId, npc, memory);
            return;
        }

        var source = GetSource(row.Params);
        if (source is not null && source != Code)
            return;

        var d = (IHasDefaultGoal)npc;
        var importance = Math.Clamp(d.DefaultGoalImportance, GoalImportance.Min, GoalImportance.Max);
        if (source == Code && row.Importance == importance && row.TargetPlayer == d.DefaultGoalTarget)
            return;

        // Importance and target follow the code; the plan and its progress stay
        await memory.Goals.UpsertAsync(row with
        {
            TargetPlayer = d.DefaultGoalTarget,
            Importance = importance,
            Params = WithSource(row.Params, Code),
            UpdatedAt = DateTimeOffset.UtcNow,
        });
    }

    /// <summary>
    /// Create the default goal (with the plan from its template) if the NPC has none of that type.
    /// Used at load, when a goal is cleared or done, and when a prompt is built.
    /// Returns true if a goal was created.
    /// </summary>
    public static async Task<bool> EnsureDefaultGoalAsync(string npcId, object npc, NpcMemorySystem memory)
    {
        if (npc is not IHasDefaultGoal d || string.IsNullOrWhiteSpace(d.DefaultGoalType) || npc is IPlayer)
            return false;

        var goals = await memory.Goals.GetAllAsync(npcId);
        if (goals.Any(g => string.Equals(g.GoalType, d.DefaultGoalType, StringComparison.OrdinalIgnoreCase)))
            return false;

        var template = d.DefaultPlanTemplate;
        var baseParams = string.IsNullOrWhiteSpace(template)
            ? JsonElement.Parse("{}")
            : GoalPlan.FromSteps(template).ToParams();

        await memory.Goals.UpsertAsync(new NpcGoal(
            npcId, d.DefaultGoalType, d.DefaultGoalTarget, WithSource(baseParams, Code), "active",
            Math.Clamp(d.DefaultGoalImportance, GoalImportance.Min, GoalImportance.Max),
            DateTimeOffset.UtcNow));
        return true;
    }
}
