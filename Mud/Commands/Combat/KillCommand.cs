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

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return Task.CompletedTask;

        var targetName = JoinArgs(args);

        // Check if already fighting someone (being attacked alone does not count)
        if (context.State.Combat.GetCombatTarget(context.PlayerId) is { } currentTarget)
        {
            var currentTargetObj = context.State.Objects!.Get<IMudObject>(currentTarget);
            context.Output($"You are already fighting {currentTargetObj?.Name ?? currentTarget}!");
            return Task.CompletedTask;
        }

        var roomId = context.GetPlayerLocation();
        if (roomId is null)
        {
            context.Output("You're not in a room.");
            return Task.CompletedTask;
        }

        // Find target in room, by name or alias
        var targetId = LivingFinder.InRoom(context.State, roomId, targetName, excludeId: context.PlayerId);
        if (targetId is null)
        {
            context.Output($"You don't see '{targetName}' here.");
            return Task.CompletedTask;
        }

        // Can't attack yourself
        if (targetId == context.PlayerId)
        {
            context.Output("You can't attack yourself!");
            return Task.CompletedTask;
        }

        // Check if target is a living thing
        var target = context.State.Objects!.Get<ILiving>(targetId);
        if (target is null)
        {
            context.Output("You can't attack that.");
            return Task.CompletedTask;
        }

        if (!target.IsAlive)
        {
            context.Output($"{target.Name} is already dead.");
            return Task.CompletedTask;
        }

        // Start combat; the target fights back
        context.State.Combat.Engage(context.PlayerId, targetId, context.State.Clock.Now);
        context.Output($"You attack {target.Name}!");

        return Task.CompletedTask;
    }
}
