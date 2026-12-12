using System.Text.RegularExpressions;

namespace JitRealm.Mud.AI;

/// <summary>Goal, plan and step markup.</summary>
public sealed partial class NpcCommandExecutor
{
    /// <summary>
    /// Process goal markups in the LLM response.
    /// [goal:type] or [goal:type target] sets a goal with default importance.
    /// [goal:clear] clears all goals (except survival).
    /// [goal:clear type] clears a specific goal type.
    /// [goal:done type] marks a specific goal as complete (clears it).
    /// </summary>
    private async Task ProcessGoalMarkupsAsync(string npcId, string response)
    {
        if (_state.MemorySystem is null)
            return;

        var clearMatch = GoalClearPattern.Match(response);
        if (clearMatch.Success)
        {
            await ClearGoalsFromMarkupAsync(npcId, clearMatch.Groups[1].Value.Trim().ToLowerInvariant());
            return;
        }

        var match = GoalMarkupPattern.Match(response);
        if (match.Success)
            await SetGoalFromMarkupAsync(npcId, match.Groups[1].Value.Trim());
    }

    private async Task ClearGoalsFromMarkupAsync(string npcId, string clearContent)
    {
        var goals = _state.MemorySystem!.Goals;
        var parts = clearContent.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);

        // [goal:clear type] or [goal:done type] names one goal; [goal:clear] means all but survival
        var goalType = parts.Length > 1 ? parts[1] : null;
        if (goalType is not null)
        {
            await goals.ClearAsync(npcId, goalType);
            _state.LlmDebugger?.LogGoalChange(npcId, "cleared", goalType);
        }
        else
        {
            await goals.ClearAllAsync(npcId, preserveSurvival: true);
            _state.LlmDebugger?.LogGoalChange(npcId, "cleared_all", "all");
        }

        await RestoreDefaultGoalIfNeededAsync(npcId, goalType);
    }

    private async Task SetGoalFromMarkupAsync(string npcId, string goalContent)
    {
        if (string.IsNullOrWhiteSpace(goalContent))
            return;

        // Clear patterns are handled separately
        if (goalContent.StartsWith("clear", StringComparison.OrdinalIgnoreCase) ||
            goalContent.StartsWith("done", StringComparison.OrdinalIgnoreCase) ||
            goalContent.StartsWith("complete", StringComparison.OrdinalIgnoreCase) ||
            goalContent.Equals("none", StringComparison.OrdinalIgnoreCase))
            return;

        // First word is type, rest is target (optional)
        var parts = goalContent.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var goalType = parts[0].ToLowerInvariant();
        var targetPlayer = parts.Length > 1 ? parts[1].Trim() : null;

        // "survive" is a drive, not a persisted goal.
        if (goalType == "survive")
            return;

        // The model sometimes copies the prompt: "[goal:[50] ...]" or "[goal:type]"
        if (!GoalTypePattern.IsMatch(goalType) || goalType is "type" or "goaltype")
        {
            _state.LlmDebugger?.LogGoalChange(npcId, "rejected", goalType);
            return;
        }

        // Normalize "player" target to actual interactor if available
        if (targetPlayer?.Equals("player", StringComparison.OrdinalIgnoreCase) == true && _currentInteractorId is not null)
        {
            var session = _state.Sessions.GetByPlayerId(_currentInteractorId);
            if (session?.PlayerName is not null)
                targetPlayer = session.PlayerName;
        }

        // A goal the NPC already has keeps its plan, its importance and, unless a new one is named, its target
        var existing = (await _state.MemorySystem!.Goals.GetAllAsync(npcId))
            .FirstOrDefault(g => string.Equals(g.GoalType, goalType, StringComparison.OrdinalIgnoreCase));

        await _state.MemorySystem!.Goals.UpsertAsync(new NpcGoal(
            NpcId: npcId,
            GoalType: existing?.GoalType ?? goalType,
            TargetPlayer: targetPlayer ?? existing?.TargetPlayer,
            Params: existing?.Params ?? System.Text.Json.JsonElement.Parse("{}"),
            Status: "active",
            Importance: existing?.Importance ?? GoalImportance.Default,  // new LLM-set goals use default importance
            UpdatedAt: DateTimeOffset.UtcNow));
        _state.LlmDebugger?.LogGoalChange(npcId, "set", goalType, targetPlayer);
    }

    /// <summary>
    /// Restore the default goal for an NPC after a goal has been completed or cleared.
    /// Uses the NPC's IHasDefaultGoal interface to determine the default goal.
    /// If goalTypeCleared is specified, only restores if it matches the default goal type.
    /// </summary>
    private async Task RestoreDefaultGoalIfNeededAsync(string npcId, string? goalTypeCleared)
    {
        var memorySystem = _state.MemorySystem;
        if (memorySystem is null)
            return;

        // Get the NPC object to check if it implements IHasDefaultGoal
        var npc = _state.Objects?.Get<IMudObject>(npcId);
        if (npc is not IHasDefaultGoal hasDefaultGoal)
            return;

        var defaultGoalType = hasDefaultGoal.DefaultGoalType;
        if (string.IsNullOrWhiteSpace(defaultGoalType))
            return;

        // If a specific goal type was cleared, only restore if it matches the default
        if (goalTypeCleared is not null &&
            !goalTypeCleared.Equals(defaultGoalType, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Check if the default goal already exists (don't duplicate)
        var existingGoals = await memorySystem.Goals.GetAllAsync(npcId);
        if (existingGoals.Any(g => g.GoalType.Equals(defaultGoalType, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        // Build goal params - include plan from template if available
        System.Text.Json.JsonElement goalParams;
        var planTemplate = hasDefaultGoal.DefaultPlanTemplate;
        if (!string.IsNullOrWhiteSpace(planTemplate))
        {
            var plan = GoalPlan.FromSteps(planTemplate);
            goalParams = plan.ToParams();
        }
        else
        {
            goalParams = System.Text.Json.JsonElement.Parse("{}");
        }

        // Restore the default goal
        var goal = new NpcGoal(
            NpcId: npcId,
            GoalType: defaultGoalType,
            TargetPlayer: hasDefaultGoal.DefaultGoalTarget,
            Params: goalParams,
            Status: "active",
            Importance: hasDefaultGoal.DefaultGoalImportance,
            UpdatedAt: DateTimeOffset.UtcNow);

        await memorySystem.Goals.UpsertAsync(goal);
        _state.LlmDebugger?.LogGoalChange(npcId, "restored_default", defaultGoalType, hasDefaultGoal.DefaultGoalTarget);
    }

    /// <summary>
    /// Process plan markups in the LLM response.
    /// [plan:step1|step2|step3] sets a plan for the highest priority goal.
    /// [plan:goalType:step1|step2|step3] sets a plan for a specific goal type.
    /// [step:done] completes the current step for the top goal.
    /// [step:goalType:done] completes the current step for a specific goal type.
    /// </summary>
    private async Task ProcessPlanMarkupsAsync(string npcId, string response)
    {
        if (_state.MemorySystem is null)
            return;

        var goals = await _state.MemorySystem.Goals.GetAllAsync(npcId);
        var activeGoals = goals.Where(g =>
            string.Equals(g.Status, "active", StringComparison.OrdinalIgnoreCase)).ToList();

        if (activeGoals.Count == 0)
            return;

        await ApplyPlanMarkupAsync(npcId, response, activeGoals);
        await ApplyStepMarkupAsync(npcId, response, activeGoals);
    }

    // The named goal, or the highest priority one
    private static NpcGoal? SelectGoal(IReadOnlyList<NpcGoal> activeGoals, string? goalType) =>
        goalType is null
            ? activeGoals.FirstOrDefault()
            : activeGoals.FirstOrDefault(g => string.Equals(g.GoalType, goalType, StringComparison.OrdinalIgnoreCase));

    // [plan:step1|step2|step3] or [plan:goalType:step1|step2|step3]
    private async Task ApplyPlanMarkupAsync(string npcId, string response, IReadOnlyList<NpcGoal> activeGoals)
    {
        var planMatch = PlanMarkupPattern.Match(response);
        if (!planMatch.Success)
            return;

        var planContent = planMatch.Groups[1].Value.Trim();
        if (string.IsNullOrWhiteSpace(planContent))
            return;

        var (targetGoalType, stepsContent) = ParseTargetedMarkup(planContent, '|');
        var targetGoal = SelectGoal(activeGoals, targetGoalType);
        if (targetGoal is null || string.IsNullOrWhiteSpace(stepsContent))
            return;

        var plan = GoalPlan.FromSteps(stepsContent);
        if (!plan.HasPlan)
            return;

        // The example "step1|step2|step3" can never be completed, so the NPC would be stuck on it
        if (plan.Steps.Any(PlaceholderStepPattern.IsMatch))
        {
            _state.LlmDebugger?.LogGoalChange(npcId, "plan_rejected", targetGoal.GoalType, stepsContent);
            return;
        }

        await _state.MemorySystem!.Goals.ModifyParamsAsync(npcId, targetGoal.GoalType, current => plan.ToParams(current));
        _state.LlmDebugger?.LogGoalChange(npcId, "plan_set", targetGoal.GoalType, $"{plan.Steps.Count} steps");
    }

    // [step:done], [step:skip], [step:goalType:done], [step:goalType:skip]
    private async Task ApplyStepMarkupAsync(string npcId, string response, IReadOnlyList<NpcGoal> activeGoals)
    {
        var stepMatch = StepActionPattern.Match(response);
        if (!stepMatch.Success)
            return;

        var (targetGoalType, action) = ParseTargetedStepAction(stepMatch.Groups[1].Value.Trim().ToLowerInvariant());
        // "[goal:done x] [step:done]" is about the goal just cleared, not the next one in line
        if (ClearsGoalOfStep(response, targetGoalType))
            return;

        var targetGoal = SelectGoal(activeGoals, targetGoalType);
        if (targetGoal is null)
            return;

        if (action is not ("done" or "complete" or "skip" or "next"))
            return;

        var goals = _state.MemorySystem!.Goals;

        // The plan is read and saved as one step, so a step marked at the same time by something else is not lost
        GoalPlan? plan = null;
        await goals.ModifyParamsAsync(npcId, targetGoal.GoalType, current =>
        {
            var stored = GoalPlan.FromParams(current);
            if (!stored.HasPlan)
                return null;

            if (action is "done" or "complete")
                stored.CompleteCurrentStep();
            else
                stored.SkipCurrentStep();

            plan = stored;
            return stored.ToParams(current);
        });

        if (plan is null)
            return;

        var actionTaken = action is "done" or "complete" ? "step_done" : "step_skip";
        if (!plan.IsComplete)
        {
            _state.LlmDebugger?.LogGoalChange(npcId, actionTaken, targetGoal.GoalType, plan.CurrentStepText ?? "unknown");
            return;
        }

        // All steps done: the goal is done
        _state.LlmDebugger?.LogGoalChange(npcId, "plan_complete", targetGoal.GoalType);
        await goals.ClearAsync(npcId, targetGoal.GoalType);
        _state.LlmDebugger?.LogGoalChange(npcId, "cleared", targetGoal.GoalType);
        await RestoreDefaultGoalIfNeededAsync(npcId, targetGoal.GoalType);
    }

    private static bool ClearsGoalOfStep(string response, string? stepGoalType)
    {
        var clearMatch = GoalClearPattern.Match(response);
        if (!clearMatch.Success)
            return false;

        var parts = clearMatch.Groups[1].Value.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var clearedType = parts.Length > 1 ? parts[1] : null;

        return clearedType is null || stepGoalType is null ||
               clearedType.Equals(stepGoalType, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Parses targeted markup like "goalType:content" or just "content".
    /// For plans: checks if first segment before ':' is a goalType (doesn't contain pipe separator).
    /// </summary>
    private static (string? GoalType, string Content) ParseTargetedMarkup(string content, char stepsDelimiter)
    {
        // Check if content contains a goalType prefix: "goalType:step1|step2|..."
        // The goalType itself should NOT contain the steps delimiter (pipe)
        var colonIndex = content.IndexOf(':');
        if (colonIndex > 0)
        {
            var possibleGoalType = content.Substring(0, colonIndex);
            // If the part before ':' contains the steps delimiter, it's not a goalType
            if (!possibleGoalType.Contains(stepsDelimiter))
            {
                var stepsContent = content.Substring(colonIndex + 1);
                return (possibleGoalType, stepsContent);
            }
        }

        // No goalType prefix found, use content as-is
        return (null, content);
    }

    /// <summary>
    /// Parses targeted step action like "goalType:done" or just "done".
    /// </summary>
    private static (string? GoalType, string Action) ParseTargetedStepAction(string content)
    {
        var validActions = new HashSet<string> { "done", "complete", "skip", "next" };

        // Check if content is a simple action
        if (validActions.Contains(content))
            return (null, content);

        // Check for "goalType:action" format
        var colonIndex = content.LastIndexOf(':');
        if (colonIndex > 0)
        {
            var action = content.Substring(colonIndex + 1);
            if (validActions.Contains(action))
            {
                var goalType = content.Substring(0, colonIndex);
                return (goalType, action);
            }
        }

        // Unknown format, return as action (will be filtered by switch)
        return (null, content);
    }
}
