using JitRealm.Mud.AI;

namespace JitRealm.Mud;

/// <summary>How a fight reads: "You attack the goblin!", "The goblin attacks you!" and so on.</summary>
internal static class CombatLines
{
    public static void Attack(
        WorldState state, string attackerId, string targetId, string roomId, RoomEvent? heard = null) =>
        Publish(state, attackerId, targetId, roomId, "$N $vattack $t!", heard: heard);

    /// <summary>One blow. Only the two in the fight read how hard it was.</summary>
    public static void Blow(WorldState state, string attackerId, string targetId, string roomId, int damage)
    {
        var toTheTwo = $"$N $vattack $t for {damage} damage!";
        Publish(state, attackerId, targetId, roomId, "$N $vattack $t!", own: toTheTwo, target: toTheTwo);
    }

    private static void Publish(
        WorldState state, string attackerId, string targetId, string roomId, string template,
        string? own = null, string? target = null, RoomEvent? heard = null) =>
        state.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Combat,
            RoomId = roomId,
            Template = template,
            OwnTemplate = own,
            TargetTemplate = target,
            Heard = heard,
            ActorId = attackerId,
            TargetId = targetId
        });
}
