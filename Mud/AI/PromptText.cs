using System.Text.RegularExpressions;

namespace JitRealm.Mud.AI;

/// <summary>Cleans text that others wrote before it is given to the LLM.</summary>
public static class PromptText
{
    // The words that start NPC markup. A model that repeats them would have its answer obeyed
    private static readonly Regex Markup = new(@"(cmd|goal|plan|step)\s*[:：]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The text with "cmd:", "goal:", "plan:" and "step:" broken up.</summary>
    public static string Neutralize(string text) => Markup.Replace(text, "$1 ");

    /// <summary>The event as an NPC is told about it.</summary>
    public static RoomEvent Neutralize(RoomEvent seen)
    {
        if (seen.Message is null || !Markup.IsMatch(seen.Message))
            return seen;

        return new RoomEvent
        {
            Type = seen.Type,
            ActorId = seen.ActorId,
            ActorName = seen.ActorName,
            Message = Neutralize(seen.Message),
            Target = seen.Target,
            Asking = seen.Asking,
            TargetId = seen.TargetId,
            Direction = seen.Direction
        };
    }
}
