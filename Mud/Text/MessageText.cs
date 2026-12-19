namespace JitRealm.Mud;

/// <summary>
/// The line a player sees for a queued message. One implementation for the multi-player server and the
/// single-player console, so the same speaker has the same name in both
/// (docs/LANGUAGE_GUIDE.md).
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
            return msg.Formatted ? msg.Content : Clean(msg.Content);

        // A room or an item that "tells" a player something is just text: "The inn tells you: ..." reads wrong
        if (msg.Type == MessageType.Tell && state.Objects?.Get<IMudObject>(msg.FromId) is { } from && from is not ILiving)
            return Clean(msg.Content);

        var speaker = Names.ForId(state, msg.FromId, NameStyle.Definite, viewerId, sentenceStart: true);
        var content = Clean(msg.Content);
        return msg.Type switch
        {
            MessageType.Tell => $"{speaker} tells you: {content}",
            MessageType.Say => $"{speaker} says: {content}",
            MessageType.Emote => $"{speaker} {content}",
            _ => content
        };
    }

    /// <summary>
    /// The text without control characters other than line breaks and tabs. Text from a player or a
    /// model must not be able to steer someone else's terminal.
    /// </summary>
    public static string Clean(string text) =>
        text.Any(IsUnwanted) ? new string(text.Where(c => !IsUnwanted(c)).ToArray()) : text;

    private static bool IsUnwanted(char c) => char.IsControl(c) && c is not ('\n' or '\r' or '\t');
}
