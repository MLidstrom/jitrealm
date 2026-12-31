using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>Shared by <c>sit</c>, <c>sleep</c> and <c>stand</c>.</summary>
public abstract class PostureCommandBase : CommandBase
{
    public override string Category => "Social";

    // They are what takes one out of a posture, so they work in every posture
    public override PostureNeeds PostureNeeded => PostureNeeds.Any;

    /// <summary>Puts the player in <paramref name="to"/> and lets the room see it.</summary>
    protected static void Change(CommandContext context, BodyPosture to, string template, string? fromAsleepTemplate = null)
    {
        if (context.GetPlayerLocation() is not { } roomId)
        {
            context.Output("You're not in a room.");
            return;
        }

        var ctx = context.CreateContext(context.PlayerId);
        var from = Posture.Of(ctx.State, roomId);
        if (to == BodyPosture.Standing)
            Posture.End(context.State, context.PlayerId);
        else
        {
            // Whoever was on the way somewhere stays here; on the way to a seat, one goes on to it
            if (context.State.Seats.Of(context.PlayerId) is null)
                context.State.Walks.Stop(context.PlayerId);
            Posture.Set(ctx.State, to, roomId);
        }
        ctx.Act(context.PlayerId, from == BodyPosture.Asleep && fromAsleepTemplate is not null ? fromAsleepTemplate : template);
    }

    protected static BodyPosture Current(CommandContext context) =>
        Posture.PostureOf(context.State, context.PlayerId);
}

public sealed class SitCommand : PostureCommandBase
{
    public override string Name => "sit";
    public override string Usage => "sit [on <chair|bench|ground>]";
    public override string Description => "Sit down on the ground where you are, or on a chair or a bench; you stand up by yourself when you walk";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (args.Length > 0)
        {
            if (Sitting.On(context.State, context.PlayerId, string.Join(" ", args)) is { } refusal)
                context.Output(refusal);
        }
        else if (Current(context) == BodyPosture.Sitting)
            context.Output("You are already sitting.");
        else if (context.State.Combat.IsInCombat(context.PlayerId))
            context.Output("Not while you are fighting.");
        else
            Change(context, BodyPosture.Sitting, "$N $vsit down.", "$N $vwake up and $vsit up.");
        return Task.CompletedTask;
    }
}

public sealed class SleepCommand : PostureCommandBase
{
    public override string Name => "sleep";
    public override string Usage => "sleep";
    public override string Description => "Fall asleep; type stand to wake up";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (Current(context) == BodyPosture.Asleep)
            context.Output("You are already asleep.");
        else if (context.State.Combat.IsInCombat(context.PlayerId))
            context.Output("Not while you are fighting.");
        else
            Change(context, BodyPosture.Asleep, "$N $vfall asleep.");
        return Task.CompletedTask;
    }
}

public sealed class StandCommand : PostureCommandBase
{
    public override string Name => "stand";
    public override IReadOnlyList<string> Aliases => new[] { "wake" };
    public override string Usage => "stand";
    public override string Description => "Stand up, or wake up";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (Current(context) == BodyPosture.Standing)
            context.Output("You are already standing.");
        else
            Change(context, BodyPosture.Standing, "$N $vstand up.", "$N $vwake up and $vstand up.");
        return Task.CompletedTask;
    }
}
