using JitRealm.Mud.AI;
using JitRealm.Mud.Security;

namespace JitRealm.Mud;

/// <summary>
/// What happens after something dies, however it was killed.
/// </summary>
public static class CombatRewards
{
    public static void HandleDeath(WorldState state, IClock clock, string? killerId, string victimId, string? roomId)
    {
        var victim = state.Objects?.Get<ILiving>(victimId);

        if (roomId is not null)
        {
            var victimName = state.Sessions.GetByPlayerId(victimId)?.PlayerName ?? victim?.Name ?? victimId;
            foreach (var session in state.Sessions.GetSessionsInRoom(roomId, state.Containers.GetContainer))
                state.Messages.Enqueue(new MudMessage(victimId, session.PlayerId, MessageType.Notice, $"{victimName} has been slain!", null));

            // The livings in the room can react to the death too
            RoomEvents.Announce(state, new RoomEvent
            {
                Type = RoomEventType.Death,
                ActorId = victimId,
                ActorName = RoomEvents.NameOf(state, victimId)
            }, roomId);
        }

        if (killerId is null || state.Objects?.Get<IPlayer>(killerId) is not { } player)
            return;

        var experience = (victim as IHasExperienceValue)?.ExperienceValue ?? victim?.MaxHP ?? 10;
        var ctx = state.CreateContext(killerId, clock);
        ctx.Notify(killerId, $"You gain {experience} experience points!");
        SafeInvoker.TryInvokeHook(() => player.AwardExperience(experience, ctx), $"AwardExperience in {killerId}");

        if (player is IOnKill onKill)
            SafeInvoker.TryInvokeHook(() => onKill.OnKill(victimId, ctx), $"OnKill in {killerId}");
    }
}
