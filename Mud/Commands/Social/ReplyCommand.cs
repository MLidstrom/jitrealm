namespace JitRealm.Mud.Commands.Social;

/// <summary>Answer the player who last told you something, without typing their name.</summary>
public sealed class ReplyCommand : CommandBase
{
    public override string Name => "reply";
    public override IReadOnlyList<string> Aliases => new[] { "r" };
    public override string Usage => "reply <message>";
    public override string Description => "Answer the last player who told you something";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return Task.CompletedTask;

        var last = context.CreateContext(context.PlayerId).State.Get<string>(WhisperCommand.LastTellKey);
        if (string.IsNullOrEmpty(last))
        {
            context.Output("Nobody has told you anything yet. Use: whisper <player> <message>");
            return Task.CompletedTask;
        }

        WhisperCommand.Send(context, last, JoinArgs(args));
        return Task.CompletedTask;
    }
}
