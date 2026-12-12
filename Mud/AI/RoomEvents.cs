using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.AI;

/// <summary>
/// Tells the livings in a room what happened there, so that each can react to it.
/// </summary>
public static class RoomEvents
{
    /// <summary>
    /// Deliver the event to every observer in the room except the one who caused it, and let each
    /// NPC that remembers things record what it saw. An observer in <paramref name="personal"/> is
    /// given its own version of the event instead.
    /// </summary>
    public static async Task BroadcastAsync(
        WorldState state, Func<string, MudContext> createContext, RoomEvent roomEvent, string roomId,
        IReadOnlyDictionary<string, RoomEvent>? personal = null)
    {
        if (state.Objects is null) return;

        foreach (var objId in state.Containers.GetContents(roomId).ToList())
        {
            // Don't notify the actor about their own action
            if (objId == roomEvent.ActorId) continue;

            var obj = state.Objects.Get<IMudObject>(objId);
            if (obj is not IRoomObserver observer) continue;

            var seen = personal is not null && personal.TryGetValue(objId, out var own) ? own : roomEvent;

            if (obj is ILlmNpc && state.MemorySystem is { } memorySystem)
            {
                // Persistent per-NPC memory promotion (best-effort, non-blocking)
                try
                {
                    var write = MemoryPromotionRules.TryCreateObserverMemory(state, objId, obj, seen, roomId, memorySystem.Retention);
                    if (write is not null)
                        memorySystem.TryEnqueueMemoryWrite(write);
                }
                catch (Exception ex)
                {
                    Log.For("Memory").LogWarning(ex, "Promotion failed");
                }
            }

            try
            {
                await observer.OnRoomEventAsync(seen, createContext(objId));
            }
            catch (Exception ex)
            {
                Log.For("RoomEvents").LogWarning(ex, "{ObserverId} failed to take in {Event}", objId, seen.Description);
            }
        }
    }

    /// <summary>
    /// Announce an event from code that cannot wait for the observers (combat, death). The game
    /// loop runs what continues from here, so this is safe to start and forget.
    /// </summary>
    public static async void Announce(WorldState state, RoomEvent roomEvent, string? roomId)
    {
        if (roomId is null) return;

        try
        {
            await BroadcastAsync(state, state.CreateContext, roomEvent, roomId);
        }
        catch (Exception ex)
        {
            Log.For("RoomEvents").LogWarning(ex, "Announcing {Event} failed", roomEvent.Description);
        }
    }

    /// <summary>The name others see for a living: a player's name, or an NPC's "a goblin".</summary>
    public static string NameOf(WorldState state, string id)
    {
        if (state.Sessions.GetByPlayerId(id)?.PlayerName is { } playerName)
            return playerName;

        return state.Objects?.Get<IMudObject>(id) switch
        {
            IPlayer player => player.PlayerName,
            ILiving living => living.ShortDescription,
            { } other => other.Name,
            _ => id
        };
    }
}
