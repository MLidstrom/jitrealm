using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>Turns one's figure in the scene. Only the one turning is told; the others see it.</summary>
public sealed class TurnCommand : CommandBase
{
    public override string Name => "turn";
    public override IReadOnlyList<string> Aliases => ["face"];
    public override string Usage => "turn <left|right|around|north|east|south|west>, or turn to <someone>";
    public override string Description => "Turn where you stand or sit";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return Task.CompletedTask;

        var (state, me) = (context.State, context.PlayerId);
        var words = args[0].Equals("to", StringComparison.OrdinalIgnoreCase) && args.Length > 1 ? args[1..] : args;
        var where = JoinArgs(words).ToLowerInvariant();
        string? refusal;
        string done;
        switch (where)
        {
            case "left" or "right":
                refusal = Turning.By(state, me, right: where == "right");
                done = $"You turn {where}.";
                break;
            case "around":
                refusal = state.Positions.FacingOf(me) is { } facing ? Turning.To(state, me, Spatial.Facing.Opposite(facing)) : Turning.NoPlan;
                done = "You turn around.";
                break;
            case "north" or "n" or "east" or "e" or "south" or "s" or "west" or "w":
                refusal = Turning.To(state, me, where[..1]);
                done = $"You turn {where[0] switch { 'n' => "north", 'e' => "east", 's' => "south", _ => "west" }}.";
                break;
            default:
                if (context.GetPlayerLocation() is not { } roomId || LivingFinder.InRoom(state, roomId, where, excludeId: me) is not { } targetId)
                {
                    context.Output($"You don't see '{JoinArgs(words)}' here.");
                    return Task.CompletedTask;
                }
                refusal = Turning.Toward(state, me, targetId);
                done = $"You turn to {Names.ForId(state, targetId, NameStyle.Definite)}.";
                break;
        }
        context.Output(refusal ?? done);
        return Task.CompletedTask;
    }
}
