using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>Autonomous goal pursuit.</summary>
public abstract partial class LivingBase
{
    /// <summary>
    /// Autonomous goal pursuit: when idle, periodically call the LLM to take one step toward goals.
    /// This is intentionally conservative and rate-limited.
    /// </summary>
    private async void ProcessAutonomousGoalThink(IMudContext ctx)
    {
        try
        {
            if (this is ILlmNpc llmNpc && ShouldThinkNow(ctx))
                await PursueGoalAsync(ctx, llmNpc);
        }
        catch (Exception ex)
        {
            // Best-effort: logged at Debug so a missing store or LLM does not flood the console
            WorldLog.Debug(ex, "Goal pursuit failed");
        }
    }

    private bool ShouldThinkNow(IMudContext ctx)
    {
        if (!AutonomousGoalPursuitEnabled || !IsAlive || !ctx.IsLlmEnabled)
            return false;

        // Don't compete with event reactions
        if (_pendingLlmEvent is not null || _isProcessingLlm)
            return false;

        // Don't talk about chores or walk off in the middle of a conversation
        if (!IsHurt && (GameNow - _lastPlayerConversationTime).TotalSeconds < GoalPauseAfterConversationSeconds)
            return false;

        // Out in the night or the weather a wanderer seeks shelter instead of going about its chores
        if (!IsHurt && WanderChance > 0 && SeeksShelter && IsBadOutside(ctx))
            return false;

        // A wandering NPC that has to stay put would only pretend to carry out its plan
        if (!IsHurt && WanderChance > 0 && IsMovementPaused)
            return false;

        // Rate-limit background thinking
        return (GameNow - _lastGoalThinkTime).TotalSeconds >= GoalThinkIntervalSeconds;
    }

    // We can't query CombatScheduler from sandboxed world access, so "danger" means low HP
    private bool IsHurt => MaxHP > 0 && HP * 100 / MaxHP <= 50;

    private async Task PursueGoalAsync(IMudContext ctx, ILlmNpc llmNpc)
    {
        var conversationsAtStart = _playerConversationCount;

        // If the memory/goals system is unavailable, this returns empty
        var goals = await ctx.GetAllGoalsAsync();
        var goal = goals.FirstOrDefault(g => string.Equals(g.Status, "active", StringComparison.OrdinalIgnoreCase));

        // Survive is a drive, not a persisted goal: if hurt, it takes priority even with no goals.
        var isHurt = IsHurt;

        if (!isHurt && goal is null)
        {
            goal = await DeriveGoalFromNeedsAsync(ctx);
            if (goal is null)
                return;
        }

        _lastGoalThinkTime = GameNow;

        var goalText = isHurt
            ? "drive: survive"
            : string.IsNullOrWhiteSpace(goal!.TargetPlayer)
                ? $"{goal.GoalType} ({goal.Status})"
                : $"{goal.GoalType} -> {goal.TargetPlayer} ({goal.Status})";

        // Last action results feed the memory query and blocked detection
        var npcId = ctx.CurrentObjectId ?? string.Empty;
        var recentResults = NpcCommandExecutor.PeekCommandResults(ctx.World.GetStateStore(npcId));
        var failureSummary = NpcCommandExecutor.BuildFailureSummary(recentResults);
        var isBlocked = NpcCommandExecutor.CountConsecutiveFailures(recentResults) >= 2;

        var planInstructions = "";
        if (!isHurt && goal is not null)
        {
            var progress = await AdvancePlanAsync(ctx, goal, isBlocked);
            if (progress is null)
                return; // handled without the LLM this tick

            goal = progress.Value.Goal;
            planInstructions = BuildPlanInstructions(goal, progress.Value.Plan, isBlocked, progress.Value.SuggestedAction);
        }

        // Include the failure summary to recall how similar problems were solved before
        var memoryQuery = $"Goal: {goalText}. NPC: {Name}. Room: {ctx.World.GetObjectLocation(npcId)}";
        if (!string.IsNullOrEmpty(failureSummary))
            memoryQuery += $" {failureSummary}";

        var npcContext = await ctx.BuildNpcContextAsync(
            this,
            focalPlayerName: isHurt ? null : goal!.TargetPlayer,
            memoryQueryText: memoryQuery);

        var userPrompt =
            $"{npcContext.BuildEnvironmentDescription()}\n\n{npcContext.BuildActionInstructions()}\n\n" +
            BuildPursueInstructions(goalText, planInstructions);

        await CallLlmForGoalAsync(ctx, llmNpc, goalText, userPrompt, conversationsAtStart);
    }

    /// <summary>
    /// How long a living waits after a goal derived from a need has ended before it derives the
    /// next one (a need never completes, so the same goal would come straight back).
    /// </summary>
    protected virtual double DerivedGoalPauseSeconds => 300.0;

    // Derive a goal from the top need (lowest level = highest priority)
    private async Task<NpcGoal?> DeriveGoalFromNeedsAsync(IMudContext ctx)
    {
        // A default goal in the code comes first: make sure it exists and use it, derive nothing
        if (this is IHasDefaultGoal hasDefault && !string.IsNullOrWhiteSpace(hasDefault.DefaultGoalType))
        {
            await ctx.SyncDefaultsAsync(force: true);
            return await ctx.GetGoalAsync();
        }

        // A derived goal that has ended is not derived again until the pause is over
        if (ctx.State.Get<string>("derived_goal") is not null)
        {
            var endedTicks = ctx.State.Get<long>("derived_goal_ended");
            if (endedTicks == 0)
            {
                ctx.State.Set("derived_goal_ended", GameNow.Ticks);
                return null;
            }

            if ((GameNow - new DateTime(endedTicks, DateTimeKind.Utc)).TotalSeconds < DerivedGoalPauseSeconds)
                return null;
        }

        var needs = await ctx.GetAllNeedsAsync();
        var topNeed = needs.FirstOrDefault(n =>
            !string.Equals(n.NeedType, "survive", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(n.Status, "active", StringComparison.OrdinalIgnoreCase));

        if (topNeed is null)
            return null;

        // IHasNeedGoalMapping first, then convention: need type becomes goal type
        var goalType = (this as IHasNeedGoalMapping)?.GetGoalForNeed(topNeed.NeedType);
        if (string.IsNullOrWhiteSpace(goalType))
            goalType = topNeed.NeedType;

        await ctx.SetGoalAsync(goalType, targetPlayer: null, status: "active", importance: GoalImportance.Default, source: "need");
        ctx.State.Set("derived_goal", goalType);
        ctx.State.Set("derived_goal_ended", 0L);
        return await ctx.GetGoalAsync();
    }

    private readonly record struct PlanProgress(NpcGoal Goal, GoalPlan Plan, string? SuggestedAction);

    /// <summary>
    /// Apply a plan template if needed and let the deterministic evaluators act on the current step.
    /// Returns null if nothing is left for the LLM to do this tick.
    /// </summary>
    private async Task<PlanProgress?> AdvancePlanAsync(IMudContext ctx, NpcGoal goal, bool isBlocked)
    {
        var plan = GoalPlan.FromParams(goal.Params);

        // If no plan exists, try a template from IHasDefaultNeeds
        if (!plan.HasPlan && this is IHasDefaultNeeds hasNeeds)
        {
            var template = hasNeeds.GetPlanTemplateForGoal(goal.GoalType);
            if (!string.IsNullOrWhiteSpace(template))
            {
                // SetGoalPlanAsync preserves other goal params
                await ctx.SetGoalPlanAsync(goal.GoalType, template);
                var refreshed = await ctx.GetGoalAsync();
                if (refreshed is null)
                    return null;

                goal = refreshed;
                plan = GoalPlan.FromParams(goal.Params);
            }
        }

        if (!plan.HasPlan || plan.IsComplete || isBlocked)
            return new PlanProgress(goal, plan, null);

        return await EvaluatePlanStepAsync(ctx, goal, plan);
    }

    // Auto-advance or skip steps that are clearly complete or blocked, without calling the LLM
    private async Task<PlanProgress?> EvaluatePlanStepAsync(IMudContext ctx, NpcGoal goal, GoalPlan plan)
    {
        var stepText = plan.CurrentStepText ?? "";
        var evaluation = ctx.EvaluateGoalStep(goal, stepText);
        if (evaluation is null)
            return new PlanProgress(goal, plan, null);

        switch (evaluation.Result)
        {
            case StepEvaluationResult.Complete:
                ctx.Trace(TraceCategory.Step, $"COMPLETE: \"{stepText}\" - {evaluation.Reason ?? "done"}");
                await ctx.AdvanceGoalStepAsync(goal.GoalType);
                break;

            case StepEvaluationResult.Blocked:
                ctx.Trace(TraceCategory.Step, $"BLOCKED: \"{stepText}\" - {evaluation.Reason ?? "cannot proceed"}");
                await ctx.SkipGoalStepAsync(goal.GoalType);
                break;

            case StepEvaluationResult.InProgress:
                if (await TryAutoMoveAsync(ctx, evaluation.SuggestedAction, stepText))
                    return null; // re-evaluate next heartbeat
                return new PlanProgress(goal, plan, evaluation.SuggestedAction);

            default:
                return new PlanProgress(goal, plan, null);
        }

        // Re-fetch the plan; a null goal means the plan was completed and the goal cleared
        var updated = await ctx.GetGoalAsync();
        return updated is null ? null : new PlanProgress(updated, GoalPlan.FromParams(updated.Params), null);
    }

    // A pathing suggestion is executed directly
    private static async Task<bool> TryAutoMoveAsync(IMudContext ctx, string? suggestedAction, string stepText)
    {
        if (suggestedAction is null || !suggestedAction.StartsWith("[cmd:go "))
            return false;

        var match = System.Text.RegularExpressions.Regex.Match(suggestedAction, @"\[cmd:go\s+(\w+)\]");
        if (!match.Success)
            return false;

        var direction = match.Groups[1].Value;
        ctx.Trace(TraceCategory.Path, $"AUTO-MOVE: go {direction} (step: \"{stepText}\")");
        await ctx.ExecuteCommandAsync($"go {direction}");
        return true;
    }

    private string BuildPlanInstructions(NpcGoal goal, GoalPlan plan, bool isBlocked, string? suggestedAction)
    {
        // Blocked (2+ consecutive failures): force a re-plan even if there is a plan
        if (isBlocked)
        {
            return
                "- BLOCKED: Your last 2+ attempts FAILED. You MUST create a NEW PLAN.\n" +
                "- Analyze WHY the actions failed and choose a DIFFERENT approach.\n" +
                "- Format: [plan:step1|step2|step3] (NOT [cmd:plan:...] - plans are separate from commands!)\n" +
                "- Output the [plan:...] markup with an optional brief emote. Nothing else.\n";
        }

        if (plan.HasPlan)
            return plan.IsComplete ? "" : BuildStepInstructions(plan, suggestedAction);

        // No plan: suggest a template if the NPC has one
        var template = (this as IHasDefaultGoal)?.DefaultPlanTemplate;
        if (string.IsNullOrWhiteSpace(template) && this is IHasNeedGoalMapping needMapping)
            template = needMapping.GetPlanTemplateForGoal(goal.GoalType);

        var suggestion = string.IsNullOrWhiteSpace(template)
            ? "- Example for farmer: [plan:visit shop|buy supplies|return to farm|tend crops]\n"
            : $"- SUGGESTED TEMPLATE for your goal: [plan:{template}]\n" +
              "- Adapt this template to the current situation, or create your own plan.\n";

        return
            "- IMPORTANT: You have NO PLAN. Your task now is to CREATE A PLAN using [plan:...] markup.\n" +
            "- Format: [plan:step1|step2|step3] (NOT [cmd:plan:...] - plans are separate from commands!)\n" +
            suggestion +
            "- Output the [plan:...] markup with an optional brief emote. Nothing else.\n";
    }

    private string BuildStepInstructions(GoalPlan plan, string? suggestedAction)
    {
        var step = plan.CurrentStepText ?? "next step";
        var pathingHint = !string.IsNullOrEmpty(suggestedAction)
            ? $"- RECOMMENDED ACTION: {suggestedAction}\n"
            : "";
        // Tell NPCs with key locations that movement is automatic
        var movementNote = this is IHasKeyLocations
            ? "- IMPORTANT: Movement between locations is AUTOMATIC - do NOT use [cmd:go]. Just emote or speak naturally.\n"
            : "";

        return
            $"- Your current plan step is: \"{step}\" ({plan.Progress})\n" +
            pathingHint +
            movementNote +
            "- Focus on completing THIS step, then use [step:done] to advance.\n" +
            "- If this step is blocked, use [step:skip] to move on.\n";
    }

    private string BuildPursueInstructions(string goalText, string planInstructions)
    {
        // NPCs with key locations have automatic movement, so don't suggest [cmd:go]
        var cmdHint = this is IHasKeyLocations
            ? "- Use [cmd:...] for actions (give, get, say) but NOT for movement (automatic).\n"
            : "- Prefer real game actions using [cmd:...] markup.\n";

        return
            $"[Autonomous drive/goal pursuit]\n" +
            $"- Current priority: {goalText}\n" +
            planInstructions +
            "- Take ONE concrete step toward this priority.\n" +
            cmdHint +
            "- If a command FAILED, make a [plan:step1|step2|...] to achieve it.\n" +
            "- If the goal is complete, use [goal:done <type>] or [goal:clear <type>].\n" +
            "- If you need to set a new goal, use [goal:<type> <optional target>].\n" +
            "- If players are present, keep it natural and non-spammy (often a brief emote is enough).";
    }

    private async Task CallLlmForGoalAsync(
        IMudContext ctx, ILlmNpc llmNpc, string goalText, string userPrompt, int conversationsAtStart)
    {
        ctx.Trace(TraceCategory.Llm, $"CALLING LLM for goal: {goalText}");
        if (HasPlayersInRoom(ctx) && !IsAttended(ctx))
            userPrompt += "\n\nNobody is paying attention to you: do not speak and do not emote. Only carry out the action.";
        var response = await ctx.LlmCompleteAsync(llmNpc.SystemPrompt, userPrompt);
        if (string.IsNullOrWhiteSpace(response))
        {
            ctx.Trace(TraceCategory.Llm, "RESPONSE: (empty)");
            return;
        }

        // A player spoke while the model was thinking: the answer to them comes first,
        // and this one was written without knowing about it
        if (_playerConversationCount != conversationsAtStart && !IsHurt)
        {
            ctx.Trace(TraceCategory.Llm, "RESPONSE: (dropped, a player started a conversation)");
            return;
        }

        var preview = response.Replace("\n", " ");
        ctx.Trace(TraceCategory.Llm, $"RESPONSE: {preview[..Math.Min(100, preview.Length)]}...");

        // Treat as a normal NPC response: bounded commands then optional speech/emote.
        // With players there who have not turned to us, we work in silence.
        var silent = HasPlayersInRoom(ctx) && !IsAttended(ctx);
        _lastLlmResponseTime = GameNow;
        await ctx.ExecuteLlmResponseAsync(response,
            canSpeak: !silent && llmNpc.Capabilities.HasFlag(NpcCapabilities.CanSpeak),
            canEmote: !silent && llmNpc.Capabilities.HasFlag(NpcCapabilities.CanEmote),
            interactorId: null);
    }
}
