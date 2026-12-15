namespace JitRealm.Mud;

/// <summary>
/// The line a player sees for a queued message. One implementation for the multi-player server and the
/// single-player console, so the same speaker has the same name in both
/// (docs/plan_language_rules_2026-12-15.md, step 3).
/// </summary>
public static class MessageText
{
    /// <summary>
    /// Notice: the text as it is. Tell, Say and Emote: the speaker first, named by <see cref="Names"/>
    /// (a player by name, Lily as Lily, an ordinary creature as "The goblin"), with a capital.
    /// </summary>
    public static string Render(WorldState state, MudMessage msg, string? viewerId = null)
    {
        if (msg.Type == MessageType.Notice)
            return msg.Content;

        // A room or an item that "tells" a player something is just text: "The inn tells you: ..." reads wrong
        if (msg.Type == MessageType.Tell && state.Objects?.Get<IMudObject>(msg.FromId) is { } from && from is not ILiving)
            return msg.Content;

        var speaker = Names.ForId(state, msg.FromId, NameStyle.Definite, viewerId, sentenceStart: true);
        return msg.Type switch
        {
            MessageType.Tell => $"{speaker} tells you: {msg.Content}",
            MessageType.Say => $"{speaker} says: {msg.Content}",
            MessageType.Emote => $"{speaker} {msg.Content}",
            _ => msg.Content
        };
    }
}
