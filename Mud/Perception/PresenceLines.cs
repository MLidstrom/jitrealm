namespace JitRealm.Mud;

/// <summary>
/// Someone or something turns up in a room, or is gone from it: "A goblin appears.". Only what is in
/// the room itself is noticed, not what someone carries.
/// </summary>
internal static class PresenceLines
{
    /// <summary>Call once the object is in its container.</summary>
    public static void Appeared(WorldState state, string id) => Publish(state, id, NameStyle.Indefinite, "appears");

    /// <summary>Call while the object still exists: afterwards it has no name.</summary>
    public static void Vanishing(WorldState state, string id) => Publish(state, id, NameStyle.Definite, "vanishes");

    private static void Publish(WorldState state, string id, NameStyle style, string verb)
    {
        if (state.Containers.GetContainer(id) is not { } roomId || state.Objects?.Get<IRoom>(roomId) is null)
            return;

        state.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Ambient,
            RoomId = roomId,
            // The name is put in as text: it is never read as a template
            Template = "$s",
            Text = $"{Names.ForId(state, id, style, sentenceStart: true)} {verb}.",
            Unseen = [id]
        });
    }
}
