namespace JitRealm.Mud.Commands.Utility;

/// <summary>Read the welcome guide again.</summary>
public sealed class GuideCommand : CommandBase
{
    public override string Name => "guide";
    public override IReadOnlyList<string> Aliases => new[] { "newbie", "welcome" };
    public override string Usage => "guide";
    public override string Description => "Read the welcome guide: first steps in the village";
    public override string Category => "Utility";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        context.Output(HelpTopics.Find("start")!);
        return Task.CompletedTask;
    }
}
