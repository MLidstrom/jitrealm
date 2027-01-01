using JitRealm.Mud.AI;

namespace JitRealm.Mud.Commands.Wizard;

/// <summary>Show or empty what an NPC remembers of a player.</summary>
public class SummaryCommand : WizardCommandBase
{
    public override string Name => "summary";
    public override string[] Aliases => Array.Empty<string>();
    public override string Usage => "summary <npc> <player> [clear]";
    public override string Description => "Show or clear what an NPC remembers of a player";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        var clear = args.Length == 3 && args[2].Equals("clear", StringComparison.OrdinalIgnoreCase);
        if (args.Length != 2 && !clear || !NpcHistory.IsPlayerName(args[1]))
        {
            context.Output($"Usage: {Usage}");
            return;
        }

        if (TraceCommand.ResolveNpc(context, args[0]) is not { } npcId)
            return;

        var summaries = context.State.Summaries;
        if (summaries.Find(npcId, args[1]) is not { Text.Length: > 0 } summary)
        {
            context.Output($"{npcId} has no summary of {args[1]}.");
            return;
        }

        if (clear)
        {
            await summaries.ClearAsync(npcId, args[1]);
            context.Output($"Cleared what {npcId} remembers of {args[1]}.");
            return;
        }

        context.Output($"{npcId} on {args[1]}, written {summary.UpdatedAt.ToLocalTime():yyyy-MM-dd HH:mm}:");
        context.Output(summary.Text);
    }
}
