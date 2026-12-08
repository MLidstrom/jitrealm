using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>Random and key location wandering.</summary>
public abstract partial class LivingBase
{
    /// <summary>
    /// Current destination room name for key location wandering.
    /// </summary>
    protected string? WanderDestination => Ctx?.State.Get<string>("_wander_destination");

    /// <summary>
    /// Unix timestamp when the NPC should leave the current location.
    /// </summary>
    protected long WanderDwellUntil => Ctx?.State.Get<long>("_wander_dwell_until") ?? 0;

    /// <summary>
    /// Set the current wander destination.
    /// </summary>
    protected void SetWanderDestination(string? destination, IMudContext ctx)
    {
        if (destination is not null)
            ctx.State.Set("_wander_destination", destination);
        else if (ctx.State.Has("_wander_destination"))
            ctx.State.Remove("_wander_destination");
    }

    /// <summary>
    /// Set when the NPC should leave the current location.
    /// </summary>
    protected void SetWanderDwellUntil(long unixTimestamp, IMudContext ctx)
    {
        if (unixTimestamp > 0)
            ctx.State.Set("_wander_dwell_until", unixTimestamp);
        else if (ctx.State.Has("_wander_dwell_until"))
            ctx.State.Remove("_wander_dwell_until");
    }

    /// <summary>
    /// Check if the NPC is currently at a key location (fuzzy match on room name).
    /// </summary>
    protected bool IsAtKeyLocation(IReadOnlyList<string> keyLocations, IRoom currentRoom)
    {
        var roomName = currentRoom.Name?.ToLowerInvariant() ?? "";

        foreach (var loc in keyLocations)
        {
            var locLower = loc.ToLowerInvariant();
            if (roomName.Contains(locLower) || locLower.Contains(roomName))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Pick the next key location to visit.
    /// </summary>
    protected string? PickNextKeyLocation(IReadOnlyList<string> keyLocations, IRoom currentRoom, bool randomize)
    {
        if (keyLocations.Count == 0)
            return null;

        // Filter out current location
        var roomName = currentRoom.Name?.ToLowerInvariant() ?? "";
        var available = keyLocations
            .Where(loc => !roomName.Contains(loc.ToLowerInvariant()) &&
                         !loc.ToLowerInvariant().Contains(roomName))
            .ToList();

        if (available.Count == 0)
        {
            // All locations match current room, just pick any
            available = keyLocations.ToList();
        }

        if (randomize)
        {
            return available[Random.Shared.Next(available.Count)];
        }
        else
        {
            // Sequential: find current index and get next
            var currentIdx = -1;
            var currentLoc = keyLocations
                .Select((loc, idx) => (loc, idx))
                .FirstOrDefault(x => roomName.Contains(x.loc.ToLowerInvariant()) ||
                                     x.loc.ToLowerInvariant().Contains(roomName));

            if (currentLoc.loc != null)
                currentIdx = currentLoc.idx;

            var nextIdx = (currentIdx + 1) % keyLocations.Count;
            return keyLocations[nextIdx];
        }
    }

    /// <summary>
    /// Find a room ID by name (fuzzy match).
    /// </summary>
    protected string? FindRoomIdByName(string roomName, IMudContext ctx)
    {
        var targetLower = roomName.ToLowerInvariant();

        foreach (var objId in ctx.World.ListObjectIds())
        {
            var room = ctx.World.GetObject<IRoom>(objId);
            if (room is null)
                continue;

            var name = room.Name?.ToLowerInvariant() ?? "";
            if (name.Contains(targetLower) ||
                objId.Contains(targetLower, StringComparison.OrdinalIgnoreCase))
            {
                return objId;
            }
        }

        return null;
    }

    /// <summary>
    /// Try to pick a destination based on the current plan step.
    /// Returns the key location that best matches the step, or null if no match.
    /// </summary>
    private string? TryPickPlanBasedDestination(NpcGoal? goal, IReadOnlyList<string> locations, IRoom currentRoom, IMudContext ctx)
    {
        if (goal is null)
            return null;

        var plan = GoalPlan.FromParams(goal.Params);
        if (!plan.HasPlan || plan.IsComplete)
            return null;

        var currentStep = plan.CurrentStepText;
        if (string.IsNullOrEmpty(currentStep))
            return null;

        var stepLower = currentStep.ToLowerInvariant();
        var currentRoomName = currentRoom.Name?.ToLowerInvariant() ?? "";

        // Try to find a key location that matches the current step
        foreach (var location in locations)
        {
            var locLower = location.ToLowerInvariant();

            // Skip if we're already at this location
            if (currentRoomName.Contains(locLower) || locLower.Contains(currentRoomName))
                continue;

            // Check if the step mentions this location
            var locWords = locLower.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length > 2)
                .ToList();

            if (locWords.Any(word => stepLower.Contains(word)))
            {
                ctx.LogDebug($"WANDER: plan step '{currentStep}' matches location '{location}'");
                return location;
            }

            // Also try to find the room and check its aliases
            var roomId = FindRoomIdByName(location, ctx);
            if (roomId is not null)
            {
                var targetRoom = ctx.World.GetObject<IRoom>(roomId);
                if (targetRoom is not null && StepMatchesRoom(stepLower, targetRoom))
                {
                    ctx.LogDebug($"WANDER: plan step '{currentStep}' matches room '{targetRoom.Name}' (via aliases)");
                    return location;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Auto-complete a plan step if it matches the location the NPC finished dwelling at.
    /// Called when dwell time expires - the NPC has had time to complete activities at this location.
    /// </summary>
    protected async Task TryAutoCompletePlanStep(IMudContext ctx, NpcGoal goal, IRoom room)
    {
        var plan = GoalPlan.FromParams(goal.Params);
        if (!plan.HasPlan || plan.IsComplete)
            return;

        var currentStep = plan.CurrentStepText;
        if (string.IsNullOrEmpty(currentStep))
            return;

        var stepLower = currentStep.ToLowerInvariant();

        // Check if the step mentions the room name or any of its aliases
        if (!StepMatchesRoom(stepLower, room))
            return;

        // Auto-complete this step
        var npcId = ctx.CurrentObjectId ?? "unknown";
        ctx.LogDebug($"PLAN: {npcId} - auto-completing step '{currentStep}' (completed activities at '{room.Name}')");

        await ctx.AdvanceGoalStepAsync(goal.GoalType);
    }

    /// <summary>
    /// Check if a plan step mentions a room (by name or aliases).
    /// </summary>
    private static bool StepMatchesRoom(string stepLower, IRoom room)
    {
        // Collect all location words: room name + all aliases
        var locationTerms = new List<string>();

        // Add room name words
        var nameLower = room.Name?.ToLowerInvariant() ?? "";
        locationTerms.AddRange(nameLower.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2));

        // Add all aliases (lowercase)
        foreach (var alias in room.Aliases)
        {
            var aliasLower = alias.ToLowerInvariant();
            locationTerms.AddRange(aliasLower.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length > 2));
        }

        // Check if step contains any location term
        return locationTerms.Any(term => stepLower.Contains(term));
    }

    /// <summary>
    /// Attempt to wander to an adjacent room based on WanderChance.
    /// If NPC implements IHasKeyLocations, wanders between key locations using PATHING_D.
    /// Otherwise, uses random wandering with backtrack avoidance.
    /// </summary>
    protected virtual async void TryWander(IMudContext ctx)
    {
        try
        {
            await WanderAsync(ctx);
        }
        catch (Exception ex)
        {
            Log.For("Npc").LogError(ex, "Wandering failed for {NpcId}", ctx.CurrentObjectId);
        }
    }

    private bool IsMovementPaused =>
        (DateTime.UtcNow - _lastInteractionTime).TotalSeconds < WanderPauseAfterInteractionSeconds;

    private async Task WanderAsync(IMudContext ctx)
    {
        // Skip if wandering is disabled or we're dead
        if (WanderChance <= 0 || !IsAlive)
            return;

        // Skip if there's a pending LLM event (let NPC react first)
        if (HasPendingLlmEvent)
            return;

        // Skip if recently interacted with a player (pause wandering during conversation)
        if (IsMovementPaused)
            return;

        // Roll against wander chance
        if (Random.Shared.Next(100) >= WanderChance)
            return;

        // Get our current location
        var myId = ctx.CurrentObjectId;
        if (myId is null)
            return;

        var roomId = ctx.World.GetObjectLocation(myId);
        if (roomId is null)
            return;

        var room = ctx.World.GetObject<IRoom>(roomId);
        if (room is null || room.Exits.Count == 0)
            return;

        // Check if this NPC uses key location wandering
        if (this is IHasKeyLocations keyLocNpc)
        {
            await TryKeyLocationWander(ctx, keyLocNpc, room, roomId);
            return;
        }

        // Fall back to random wandering
        await TryRandomWander(ctx, room);
    }

    /// <summary>
    /// Key location wandering: travel between designated locations, dwell 5-10 min at each.
    /// Uses PATHING_D for navigation.
    /// </summary>
    private async Task TryKeyLocationWander(IMudContext ctx, IHasKeyLocations keyLocNpc, IRoom room, string roomId)
    {
        var npcId = ctx.CurrentObjectId ?? "unknown";

        // Goal-specific locations override the defaults
        var currentGoal = await ctx.GetGoalAsync();
        var goalType = currentGoal?.GoalType;
        var locations = (goalType != null ? keyLocNpc.GetLocationsForGoal(goalType) : null)
                        ?? keyLocNpc.DefaultKeyLocations;

        if (locations.Count == 0)
        {
            ctx.LogDebug($"WANDER: {npcId} - no key locations, random wander");
            await TryRandomWander(ctx, room);
            return;
        }

        if (IsAtKeyLocation(locations, room))
        {
            if (IsStillDwelling(ctx, keyLocNpc, room))
                return;

            currentGoal = await LeaveKeyLocationAsync(ctx, keyLocNpc, currentGoal, locations, room);
        }

        var destination = WanderDestination;
        if (string.IsNullOrEmpty(destination))
        {
            destination = PickDestination(ctx, keyLocNpc, currentGoal, locations, room);
            if (destination is null)
            {
                ctx.LogDebug($"WANDER: {npcId} - no destination available, random wander");
                await TryRandomWander(ctx, room);
                return;
            }

            SetWanderDestination(destination, ctx);
            ctx.LogDebug($"WANDER: {npcId} - picked destination '{destination}' (from '{room.Name}')");
        }

        await StepTowardAsync(ctx, keyLocNpc, room, roomId, destination);
    }

    private int BeginDwell(IMudContext ctx, IHasKeyLocations keyLocNpc)
    {
        var (minSec, maxSec) = keyLocNpc.DwellDuration;
        var dwellSeconds = Random.Shared.Next(minSec, maxSec + 1);
        SetWanderDwellUntil(ctx.World.Now.ToUnixTimeSeconds() + dwellSeconds, ctx);
        return dwellSeconds;
    }

    // At a key location: start dwelling on arrival, and stay until the dwell time is up
    private bool IsStillDwelling(IMudContext ctx, IHasKeyLocations keyLocNpc, IRoom room)
    {
        var dwellUntil = WanderDwellUntil;
        if (dwellUntil != 0)
            return ctx.World.Now.ToUnixTimeSeconds() < dwellUntil; // not logged: too spammy

        var dwellSeconds = BeginDwell(ctx, keyLocNpc);
        SetWanderDestination(null, ctx);
        ctx.LogDebug($"WANDER: {ctx.CurrentObjectId} - arrived at '{room.Name}', dwelling {dwellSeconds}s");
        return true;
    }

    // Dwell time expired: complete the plan step for this location and head for the next one
    private async Task<NpcGoal?> LeaveKeyLocationAsync(
        IMudContext ctx, IHasKeyLocations keyLocNpc, NpcGoal? currentGoal, IReadOnlyList<string> locations, IRoom room)
    {
        if (currentGoal != null)
            await TryAutoCompletePlanStep(ctx, currentGoal, room);

        // The goal may have updated params
        currentGoal = await ctx.GetGoalAsync();

        var nextLoc = PickDestination(ctx, keyLocNpc, currentGoal, locations, room);
        if (nextLoc != null)
        {
            SetWanderDestination(nextLoc, ctx);
            SetWanderDwellUntil(0, ctx);
            ctx.LogDebug($"WANDER: {ctx.CurrentObjectId} - dwell expired at '{room.Name}', heading to '{nextLoc}'");
        }

        return currentGoal;
    }

    // Prefer the destination named by the plan, otherwise another key location
    private string? PickDestination(
        IMudContext ctx, IHasKeyLocations keyLocNpc, NpcGoal? goal, IReadOnlyList<string> locations, IRoom room) =>
        TryPickPlanBasedDestination(goal, locations, room, ctx)
        ?? PickNextKeyLocation(locations, room, keyLocNpc.RandomizeOrder);

    private async Task StepTowardAsync(
        IMudContext ctx, IHasKeyLocations keyLocNpc, IRoom room, string roomId, string destination)
    {
        var npcId = ctx.CurrentObjectId ?? "unknown";

        var destRoomId = FindRoomIdByName(destination, ctx);
        if (destRoomId is null)
        {
            ctx.LogDebug($"WANDER: {npcId} - can't find room '{destination}', random wander");
            SetWanderDestination(null, ctx);
            await TryRandomWander(ctx, room);
            return;
        }

        var pathingD = ctx.World.GetDaemon<IPathingDaemon>("PATHING_D");
        if (pathingD is null)
        {
            ctx.LogDebug($"WANDER: {npcId} - no PATHING_D, random wander");
            await TryRandomWander(ctx, room);
            return;
        }

        var nextDir = pathingD.GetNextDirection(roomId, destRoomId);
        if (nextDir is null)
        {
            // No path: either already there or unreachable
            var path = pathingD.FindPath(roomId, destRoomId);
            SetWanderDestination(null, ctx);
            if (path.Found && path.Directions.Count == 0)
            {
                var dwellSeconds = BeginDwell(ctx, keyLocNpc);
                ctx.LogDebug($"WANDER: {npcId} - reached '{destination}', dwelling {dwellSeconds}s");
                return;
            }

            ctx.LogDebug($"WANDER: {npcId} - no path to '{destination}', random wander");
            await TryRandomWander(ctx, room);
            return;
        }

        // Remember where we'll be coming from after moving
        var opposite = GetOppositeDirection(nextDir);
        if (opposite is not null)
            SetLastCameFrom(opposite, ctx);

        ctx.LogDebug($"WANDER: {npcId} - go {nextDir} toward '{destination}'");
        await ctx.ExecuteCommandAsync($"go {nextDir}");
    }

    /// <summary>
    /// Random wandering: pick a random adjacent room, avoiding backtracking.
    /// Hidden exits are excluded - NPCs don't know about secret passages.
    /// </summary>
    private async Task TryRandomWander(IMudContext ctx, IRoom room)
    {
        // Filter out hidden exits - NPCs shouldn't use secret passages
        var exits = room.Exits.Keys.Where(e => !room.HiddenExits.Contains(e)).ToList();
        if (exits.Count == 0)
            return;

        // If we came from a direction, reduce chance of going back that way
        var lastFrom = LastCameFrom;
        string chosenDirection;

        if (lastFrom is not null && exits.Count > 1)
        {
            // 80% chance to pick a direction that's NOT where we came from
            if (Random.Shared.NextDouble() < 0.8)
            {
                // Filter out the direction we came from
                var otherExits = exits.Where(e => !e.Equals(lastFrom, StringComparison.OrdinalIgnoreCase)).ToList();
                if (otherExits.Count > 0)
                {
                    chosenDirection = otherExits[Random.Shared.Next(otherExits.Count)];
                }
                else
                {
                    // All exits lead back, just pick one
                    chosenDirection = exits[Random.Shared.Next(exits.Count)];
                }
            }
            else
            {
                // 20% chance to backtrack or pick any direction
                chosenDirection = exits[Random.Shared.Next(exits.Count)];
            }
        }
        else
        {
            // No prior direction, pick randomly
            chosenDirection = exits[Random.Shared.Next(exits.Count)];
        }

        // Remember the opposite direction (where we'll be coming from after moving)
        var opposite = GetOppositeDirection(chosenDirection);
        if (opposite is not null)
        {
            SetLastCameFrom(opposite, ctx);
        }

        // Execute the move command
        await ctx.ExecuteCommandAsync($"go {chosenDirection}");
    }
}
