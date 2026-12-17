namespace JitRealm.Mud.Commands;

/// <summary>
/// The line for a command that only looks at something (look, examine, read, consider, inventory,
/// equipment). Commands that do something publish their own line, and private ones (score, who,
/// help, ...) have none.
/// </summary>
public static class ObservedActions
{
    /// <summary>
    /// What players see of a command that only looks at something. Called before the command runs, so
    /// that the line comes before what the command answers. Commands that do something publish their
    /// own line.
    /// </summary>
    public static void Show(CommandContext context, ICommand command, string[] args)
    {
        if (context.GetPlayerLocation() is not { } roomId)
            return;

        var happening = new Happening
        {
            Kind = HappeningKind.Action,
            RoomId = roomId,
            Template = "",
            ActorId = context.PlayerId
        };

        var words = args.Length > 0 && args[0].Equals("at", StringComparison.OrdinalIgnoreCase) ? args.Skip(1) : args;
        var what = string.Join(' ', words);

        switch (command.Name)
        {
            case "inventory":
                happening = happening with
                {
                    Template = "$N $vcheck what they are carrying.",
                    OwnTemplate = "$N $vcheck what $N $vbe carrying."
                };
                break;
            case "equipment":
                happening = happening with { Template = "$N $vcheck $p equipment." };
                break;
            case "look" when what.Length == 0 || what.Equals("around", StringComparison.OrdinalIgnoreCase):
                happening = happening with { Template = "$N $vlook around." };
                break;
            case "look" or "examine" or "read" or "consider" when what.Length > 0:
                var (targetId, thing) = Resolve(context, roomId, what);
                if (targetId is null && thing is null)
                    return;
                if (command.Name == "consider" && targetId is null)
                    return;
                if (command.Name == "read" && targetId is not null)
                    return;

                var verb = command.Name switch
                {
                    "look" => "$vlook at",
                    "examine" => "$vexamine",
                    "read" => "$vread",
                    _ => "$vsize up"
                };
                happening = happening with
                {
                    Template = $"$N {verb} {(targetId is null ? "$o" : "$t")}.",
                    TargetId = targetId,
                    Object = thing
                };
                break;
            default:
                return;
        }

        context.State.Notifier.Publish(happening);
    }

    // The living or the thing that is meant, named as the game names it rather than as it was typed
    private static (string? TargetId, string? Thing) Resolve(CommandContext context, string roomId, string what)
    {
        var finder = context.CreateContext(context.PlayerId);
        if (finder.FindItem(what, context.PlayerId) is { } carried)
            return (null, context.State.Objects?.Get<IItem>(carried)?.ShortDescription);

        if (LivingFinder.InRoom(context.State, roomId, what, excludeId: context.PlayerId) is { } living)
            return (living, null);

        if (finder.FindItem(what, roomId) is { } lying && context.State.Objects?.Get<IItem>(lying) is { } item)
            return (null, item.ShortDescription);

        var detail = context.GetCurrentRoom()?.Details.Keys
            .FirstOrDefault(k => what.Contains(k, StringComparison.OrdinalIgnoreCase));
        return (null, detail is null ? null : $"the {detail}");
    }
}
