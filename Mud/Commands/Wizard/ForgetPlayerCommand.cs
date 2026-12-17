using JitRealm.Mud.AI;

namespace JitRealm.Mud.Commands.Wizard;

/// <summary>Remove a player from what every NPC has seen and heard.</summary>
public class ForgetPlayerCommand : WizardCommandBase
{
    public override string Name => "forgetplayer";
    public override string[] Aliases => Array.Empty<string>();
    public override string Usage => "forgetplayer <player>";
    public override string Description => "Erase a player from the NPCs' event histories";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (args.Length != 1 || !NpcHistory.IsPlayerName(args[0]))
        {
            context.Output($"Usage: {Usage}");
            return;
        }

        var removed = await context.State.History.ErasePlayerAsync(args[0]);
        context.Output($"Erased {removed} rows about {args[0]} from the NPC histories. Long-term memories are not touched.");
    }
}
