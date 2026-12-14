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
        Reward(state, clock, killerId, player, victimId, experience, shared: false);

        // The killer's group mates who are there share the kill: the same experience, and credit for bounties
        if (roomId is not null)
        {
            foreach (var mateId in state.Parties.MatesOf(killerId))
            {
                if (state.Containers.GetContainer(mateId) != roomId) continue;
                if (state.Objects?.Get<IPlayer>(mateId) is not { } mate || mate.HP <= 0) continue;

                Reward(state, clock, mateId, mate, victimId, experience, shared: true);
            }
        }
    }

    private static void Reward(WorldState state, IClock clock, string playerId, IPlayer player, string victimId, int experience, bool shared)
    {
        var ctx = state.CreateContext(playerId, clock);
        ctx.Notify(playerId, shared
            ? $"You share in the kill and gain {experience} experience points!"
            : $"You gain {experience} experience points!");
        SafeInvoker.TryInvokeHook(() => player.AwardExperience(experience, ctx), $"AwardExperience in {playerId}");

        if (player is IOnKill onKill)
            SafeInvoker.TryInvokeHook(() => onKill.OnKill(victimId, ctx), $"OnKill in {playerId}");
    }
}
