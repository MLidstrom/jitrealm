using System.Text.RegularExpressions;
using JitRealm.Mud.AI;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Shows what a player does to the room. Whoever the text names sees it as aimed at them
/// ("Mats pinches your butt."); everyone else sees it as written ("Mats pinches Lily's butt.").
/// </summary>
public static class Mentions
{
    /// <summary>The livings in the room that the text names, with the name that matched.</summary>
    public static Dictionary<string, string> Find(CommandContext context, string roomId, string text)
    {
        var found = new Dictionary<string, string>();
        if (context.State.Objects is null)
            return found;

        foreach (var id in context.State.Containers.GetContents(roomId).ToList())
        {
            if (id == context.PlayerId)
                continue;

            IEnumerable<string> names;
            if (context.State.Sessions.GetByPlayerId(id) is { } session)
                names = new[] { session.PlayerName ?? "" };
            else if (context.State.Objects.Get<IMudObject>(id) is ILiving living)
                names = living.Aliases.Append(living.Name);
            else
                continue;

            foreach (var name in names.Where(n => n.Length >= 2).OrderByDescending(n => n.Length))
            {
                if (NamePattern(name).IsMatch(text))
                {
                    found[id] = name;
                    break;
                }
            }
        }

        return found;
    }

    /// <summary>The text as the named one sees it: their name becomes "you", "Lily's" becomes "your".</summary>
    public static string AsSeenBy(string text, string name) =>
        NamePattern(name).Replace(text, m => m.Groups["possessive"].Success ? "your" : "you");

    private static Regex NamePattern(string name) =>
        new($@"(?<![\w])(?:{Regex.Escape(name)})(?<possessive>'s)?(?![\w])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// The player does <paramref name="action"/> in the room: the other players see it, and the livings
    /// there can react to it.
    /// </summary>
    public static async Task PerformAsync(CommandContext context, string roomId, string action)
    {
        var actorName = context.Session.PlayerName ?? "Someone";
        var mentioned = Find(context, roomId, action);

        if (mentioned.Count == 0)
        {
            context.State.Messages.Enqueue(new MudMessage(context.PlayerId, null, MessageType.Emote, action, roomId));
        }
        else
        {
            // Each player gets their own line
            foreach (var session in context.State.Sessions.GetSessionsInRoom(roomId, context.State.Containers.GetContainer))
            {
                if (session.PlayerId is not { } playerId || playerId == context.PlayerId)
                    continue;

                var seen = mentioned.TryGetValue(playerId, out var name) ? AsSeenBy(action, name) : action;
                context.State.Messages.Enqueue(new MudMessage(context.PlayerId, playerId, MessageType.Notice, $"{actorName} {seen}", null));
            }
        }

        // The livings that are named get the event as aimed at them
        var personal = new Dictionary<string, RoomEvent>();
        foreach (var (id, name) in mentioned)
        {
            personal[id] = new RoomEvent
            {
                Type = RoomEventType.Emote,
                ActorId = context.PlayerId,
                ActorName = actorName,
                Message = AsSeenBy(action, name),
                Target = name
            };
        }

        var general = new RoomEvent
        {
            Type = RoomEventType.Emote,
            ActorId = context.PlayerId,
            ActorName = actorName,
            Message = action
        };

        await RoomEvents.BroadcastAsync(context.State, context.CreateContext, general, roomId, personal);
    }
}
