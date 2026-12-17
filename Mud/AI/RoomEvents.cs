namespace JitRealm.Mud.AI;

/// <summary>Helpers for the events that livings react to. They reach them through <see cref="RoomNotifier"/>.</summary>
public static class RoomEvents
{
    /// <summary>The name others see for a living: a player's name, or an NPC's "a goblin".</summary>
    public static string NameOf(WorldState state, string id) =>
        Names.ForId(state, id, NameStyle.Indefinite);
}
