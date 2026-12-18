using JitRealm.Mud.Diagnostics;

namespace JitRealm.Mud.Commands.Wizard;

/// <summary>Show how much memory, disk and database the game takes.</summary>
public sealed class UsageCommand : WizardCommandBase
{
    public override string Name => "usage";
    public override string Usage => "usage";
    public override string Description => "Show memory, disk and database use";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (context.State.Usage is not { } report)
        {
            context.Output("Usage figures are not available.");
            return;
        }

        context.Output(UsageReport.Describe(await report.MeasureAsync()));
        context.Output($"Followed over time in {report.LogPath}");
    }
}
