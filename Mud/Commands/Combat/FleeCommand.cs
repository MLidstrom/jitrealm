using JitRealm.Mud.Commands.Navigation;
using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Combat;

/// <summary>
/// Attempt to flee from combat.
/// </summary>
public class FleeCommand : CommandBase
{
    public override string Name => "flee";
    public override IReadOnlyList<string> Aliases => new[] { "retreat" };
    public override string Usage => "flee";
    public override string Description => "Attempt to escape combat";
    public override string Category => "Combat";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!context.State.Combat.IsInCombat(context.PlayerId))
        {
            context.Output("You're not in combat.");
            return;
        }

        // One who flees gets to their feet first; fleeing is never refused for sitting
        Posture.StandForFight(context.State, context.PlayerId, null, (id, text) => context.CreateContext(id).Notify(id, text));

        var exitDir = context.State.Combat.AttemptFlee(context.PlayerId, context.State, context.State.Clock);

        if (exitDir is null)
        {
            if (context.GetPlayerLocation() is { } roomId)
            {
                context.State.Notifier.Publish(new Happening
                {
                    Kind = HappeningKind.Movement,
                    RoomId = roomId,
                    Template = "$N $vtry to flee but $vfail!",
                    ActorId = context.PlayerId
                });
            }

            return;
        }

        // Those who follow are left behind: fleeing is not a walk
        await GoCommand.WalkAsync(context, exitDir, leaving: "$N $vflee $o!", followLevels: 0);
    }
}
