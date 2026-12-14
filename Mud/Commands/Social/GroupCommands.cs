using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>Play together: invite, accept, leave, and see who is in the group.</summary>
public sealed class GroupCommand : CommandBase
{
    public override string Name => "group";
    public override IReadOnlyList<string> Aliases => new[] { "party" };
    public override string Usage => "group | group invite <player> | group accept | group decline | group leave | group kick <player>";
    public override string Description => "Form a group with other players: they share what you kill, and talk with gt";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args) =>
        PartyActions.RunGroupAsync(context.State, context.PlayerId, args, context.Output);
}

/// <summary>Talk to the group.</summary>
public sealed class GroupTellCommand : CommandBase
{
    public override string Name => "gt";
    public override IReadOnlyList<string> Aliases => new[] { "gsay" };
    public override string Usage => "gt <message>";
    public override string Description => "Say something to everyone in your group, wherever they are";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        PartyActions.RunTell(context.State, context.PlayerId, args, context.Output);
        return Task.CompletedTask;
    }
}

/// <summary>The open chat channel, for everyone who has it on.</summary>
public sealed class ChatCommand : CommandBase
{
    public override string Name => "chat";
    public override IReadOnlyList<string> Aliases => new[] { "ooc" };
    public override string Usage => "chat <message> | chat on | chat off";
    public override string Description => "Talk to every player who has the chat channel on, wherever they are";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        ChatChannel.Run(context.State, context.PlayerId, args, context.Output);
        return Task.CompletedTask;
    }
}
