using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Say that you are away from the keyboard. Anything else you type brings you back; so does
/// <c>afk</c> again, without text.
/// </summary>
public sealed class AfkCommand : CommandBase
{
    public override string Name => "afk";
    public override string Usage => "afk [<what you are doing>]";
    public override string Description => "Show that you are away from the keyboard, e.g. afk eating";
    public override string Category => "Social";
    public override PostureNeeds PostureNeeded => PostureNeeds.Any;

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        var state = context.CreateContext(context.PlayerId).State;
        var text = JoinArgs(args).Trim();

        // "afk" again, with nothing to add, ends it
        if (text.Length == 0 && AwayStatus.IsAway(state))
        {
            AwayStatus.Clear(state);
            context.Output("You are no longer away.");
            return Task.CompletedTask;
        }

        var cleaned = text.Length == 0 ? null : PlayerProfile.Clean(text, AwayStatus.MaxLength);
        if (text.Length > 0 && cleaned is null)
        {
            context.Output($"Usage: {Usage}");
            return Task.CompletedTask;
        }

        AwayStatus.Set(state, cleaned, context.State.Clock.Now);
        context.Output("You are away. Type anything and you are back.");
        return Task.CompletedTask;
    }
}
