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
    public static Dictionary<string, string> Find(WorldState state, string roomId, string actorId, string text)
    {
        var found = new Dictionary<string, string>();
        if (state.Objects is null)
            return found;

        foreach (var id in state.Containers.GetContents(roomId).ToList())
        {
            if (id == actorId)
                continue;

            IEnumerable<string> names;
            if (state.Sessions.GetByPlayerId(id) is { } session)
                names = new[] { session.PlayerName ?? "" };
            else if (state.Objects.Get<IMudObject>(id) is ILiving living)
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

    /// <summary>
    /// The text as the named one sees it: their name becomes "you" and "Lily's" becomes "your". An
    /// article in front of the name goes with it ("pokes the troll" gives "pokes you"), and the verb
    /// after it agrees ("Bob is here" gives "you are here").
    /// </summary>
    public static string AsSeenBy(string text, string name) =>
        NamePattern(name).Replace(text, m =>
        {
            if (m.Groups["possessive"].Success)
                return "your";

            var verb = m.Groups["verb"].Value.ToLowerInvariant() switch
            {
                "is" => " are",
                "was" => " were",
                "has" => " have",
                "does" => " do",
                _ => ""
            };
            return "you" + verb;
        });

    private static Regex NamePattern(string name) =>
        new($@"(?<![\w])(?:(?:the|an|a)\s+)?(?:{Regex.Escape(name)})(?:(?<possessive>'s)(?![\w])|(?![\w])(?:\s+(?<verb>is|was|has|does)(?![\w]))?)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// Show what someone does with words of their own or aimed at whoever they name: those named read
    /// "you", the others read it as written. <paramref name="predicate"/> is a template without the one
    /// acting ("$s", "$vbow to $s.").
    /// </summary>
    public static Dictionary<string, string> Publish(
        WorldState state, string roomId, string actorId, string predicate, string? text, string? ownTemplate = null,
        RoomEvent? heard = null, Func<Dictionary<string, string>, Dictionary<string, RoomEvent>>? heardByNamed = null)
    {
        var action = MessageTemplate.Predicate(predicate, text);
        var mentioned = Find(state, roomId, actorId, action);
        // The figure does it first, and then the room reads it
        state.Gestures.Do(actorId, action);

        state.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Action,
            RoomId = roomId,
            Template = $"$N {predicate}",
            OwnTemplate = ownTemplate,
            ActorId = actorId,
            Text = text,
            Heard = heard,
            HeardByViewer = heardByNamed?.Invoke(mentioned),
            TextByViewer = text is null
                ? null
                : mentioned.ToDictionary(m => m.Key, m => AsSeenBy(text, m.Value))
        });

        return mentioned;
    }

    /// <summary>
    /// The player does something in the room: all there see it, those it names as aimed at them, and
    /// the livings can react to it.
    /// </summary>
    public static void Perform(
        CommandContext context, string roomId, string predicate, string? text, string? ownTemplate = null)
    {
        var action = MessageTemplate.Predicate(predicate, text);
        var general = Emote(context, action);
        // What a player writes stands as it is written, but the figure sits down or gets up
        context.State.NpcCommands.WithPosture(context.PlayerId, action);

        // The livings that are named get the event as aimed at them
        Publish(context.State, roomId, context.PlayerId, predicate, text, ownTemplate, general,
            mentioned => mentioned.ToDictionary(
                m => m.Key,
                m => Emote(context, AsSeenBy(action, m.Value), target: m.Value)));
    }

    /// <summary>
    /// The player does something to one living in the room ("$vbow to $t."): it is named as the game
    /// names it, whatever was typed.
    /// </summary>
    public static void PerformAt(CommandContext context, string roomId, string predicate, string targetId)
    {
        if (context.State.Objects?.Get<IMudObject>(targetId) is not { } target)
            return;

        context.State.Gestures.TurnTo(context.PlayerId, targetId);
        var name = Names.ForId(context.State, targetId, NameStyle.Definite);
        var targetName = context.State.Sessions.GetByPlayerId(targetId)?.PlayerName ?? target.Name;
        context.State.Notifier.Publish(new Happening
        {
            Kind = HappeningKind.Action,
            RoomId = roomId,
            Template = $"$N {predicate}",
            ActorId = context.PlayerId,
            TargetId = targetId,
            Heard = Emote(context, MessageTemplate.Predicate(predicate.Replace("$t", name))),
            HeardByViewer = new Dictionary<string, RoomEvent>
            {
                [targetId] = Emote(context, MessageTemplate.Predicate(predicate.Replace("$t", "you")), targetName)
            }
        });
    }

    private static RoomEvent Emote(CommandContext context, string action, string? target = null) => new()
    {
        Type = RoomEventType.Emote,
        ActorId = context.PlayerId,
        ActorName = context.Session.PlayerName ?? "Someone",
        Message = action,
        Target = target
    };
}
