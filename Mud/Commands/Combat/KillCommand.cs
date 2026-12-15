using JitRealm.Mud.AI;
namespace JitRealm.Mud.Commands.Combat;

/// <summary>
/// Start combat with a target.
/// </summary>
public class KillCommand : CommandBase
{
    public override string Name => "kill";
    public override IReadOnlyList<string> Aliases => new[] { "attack" };
    public override string Usage => "kill <target>";
    public override string Description => "Attack a target";
    public override string Category => "Combat";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return;

        var targetName = JoinArgs(args);

        // Check if already fighting someone (being attacked alone does not count)
        if (context.State.Combat.GetCombatTarget(context.PlayerId) is { } currentTarget)
        {
            var currentTargetObj = context.State.Objects!.Get<IMudObject>(currentTarget);
            context.Output($"You are already fighting {(currentTargetObj is null ? currentTarget : Names.For(currentTargetObj, NameStyle.Definite))}!");
            return;
        }

        var roomId = context.GetPlayerLocation();
        if (roomId is null)
        {
            context.Output("You're not in a room.");
            return;
        }

        // Find target in room, by name or alias
        var targetId = LivingFinder.InRoom(context.State, roomId, targetName, excludeId: context.PlayerId);
        if (targetId is null)
        {
            context.Output($"You don't see '{targetName}' here.");
            return;
        }

        // Can't attack yourself
        if (targetId == context.PlayerId)
        {
            context.Output("You can't attack yourself!");
            return;
        }

        // Check if target is a living thing
        var target = context.State.Objects!.Get<ILiving>(targetId);
        if (target is null)
        {
            context.Output("You can't attack that.");
            return;
        }

        if (!target.IsAlive)
        {
            context.Output($"{Names.For(target, NameStyle.Definite, null, true)} is already dead.");
            return;
        }

        if (CombatRules.RefusalReason(context.State, context.PlayerId, targetId) is { } refusal)
        {
            context.Output(refusal);
            return;
        }

        // Start combat; the target fights back
        context.State.Combat.Engage(context.PlayerId, targetId, context.State.Clock.Now);
        context.Output($"You attack {Names.For(target, NameStyle.Definite)}!");

        await context.TriggerRoomEventAsync(new RoomEvent
        {
            Type = RoomEventType.Combat,
            ActorId = context.PlayerId,
            ActorName = context.Session.PlayerName ?? "Someone",
            Target = target.ShortDescription,
            TargetId = targetId
        }, roomId);
    }
}
