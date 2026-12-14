using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>Say something good of another player, so the village hears of it.</summary>
public sealed class PraiseCommand : CommandBase
{
    public override string Name => "praise";
    public override IReadOnlyList<string> Aliases => Array.Empty<string>();
    public override string Usage => "praise <player>";
    public override string Description => "Tell the village a player has been good to you or to others (once a day per player)";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args) =>
        ReputationActions.MarkAsync(context, args, praise: true);
}

/// <summary>Warn the village of another player.</summary>
public sealed class WarnCommand : CommandBase
{
    public override string Name => "warn";
    public override IReadOnlyList<string> Aliases => Array.Empty<string>();
    public override string Usage => "warn <player>";
    public override string Description => "Tell the village a player has treated you or others badly (once a day per player)";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args) =>
        ReputationActions.MarkAsync(context, args, praise: false);
}

/// <summary>What the village thinks of a player.</summary>
public sealed class ReputationCommand : CommandBase
{
    public override string Name => "reputation";
    public override IReadOnlyList<string> Aliases => new[] { "rep", "standing" };
    public override string Usage => "reputation [player]";
    public override string Description => "See how the village thinks of you or of another player";
    public override string Category => "Social";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (context.State.Reputation is not { } reputation)
        {
            context.Output("The village keeps no standing here.");
            return;
        }

        var name = args.Length > 0 ? args[0] : context.Session.PlayerName;
        var standing = name is null ? null : await reputation.GetAsync(name);
        if (standing is null)
        {
            context.Output($"There is no player named '{args[0]}'.");
            return;
        }

        var who = args.Length > 0 ? name : "You are";
        context.Output(args.Length > 0
            ? $"The village thinks of {name} as {standing.Title}. Praised by {standing.Praise}, warned of by {standing.Warnings}."
            : $"{who} {standing.Title} in the village. Praised by {standing.Praise}, warned of by {standing.Warnings}.");
    }
}

internal static class ReputationActions
{
    public static async Task MarkAsync(CommandContext context, string[] args, bool praise)
    {
        if (args.Length == 0)
        {
            context.Output($"Usage: {(praise ? "praise" : "warn")} <player>");
            return;
        }

        if (context.State.Reputation is not { } reputation || context.Session.PlayerName is not { } me)
        {
            context.Output("The village keeps no standing here.");
            return;
        }

        var result = await reputation.MarkAsync(me, args[0], praise);
        context.Output(result switch
        {
            MarkResult.Done => praise ? $"The village hears you speak well of {args[0]}." : $"The village hears your warning about {args[0]}.",
            MarkResult.NoSuchPlayer => $"There is no player named '{args[0]}'.",
            MarkResult.Yourself => "The village does not take your word about yourself.",
            MarkResult.TooNew => $"The village does not know you well enough yet. Spend {ReputationService.MinHoursToMark} hour here first.",
            _ => $"You have already told the village about {args[0]} today."
        });
    }
}
