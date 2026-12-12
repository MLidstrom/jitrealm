using JitRealm.Mud.AI;

namespace JitRealm.Mud.Commands;

/// <summary>
/// What the others in the room see of a command: an emote such as "eats the bread." that every
/// living there can react to. Commands that tell the room themselves (say, go, get, the social
/// emotes, kill) are not in the table, and neither are private ones (score, who, help, ...).
/// </summary>
public static class ObservedActions
{
    /// <summary>The emote others see for a registered command, or null if nobody sees it.</summary>
    public static string? Describe(string commandName, string[] args)
    {
        var what = string.Join(' ', args);

        return commandName switch
        {
            "look" => Look(args),
            "examine" => args.Length == 0 ? null : $"examines {what}.",
            "read" => args.Length == 0 ? null : $"reads {what}.",
            "consider" => args.Length == 0 ? null : $"sizes up {what}.",
            "inventory" => "checks what they are carrying.",
            "equipment" => "checks their equipment.",
            "equip" => args.Length == 0 ? null : $"equips {what}.",
            "unequip" => args.Length == 0 ? null : $"takes off {what}.",
            "eat" => args.Length == 0 ? null : $"eats {what}.",
            "drink" => args.Length == 0 ? null : $"drinks {what}.",
            "flee" => "tries to flee.",
            "exchange" => "exchanges some coins.",
            // Who is whispered to is seen, what is whispered is not
            "whisper" => args.Length == 0 ? null : $"whispers something to {args[0]}.",
            _ => null
        };
    }

    // "look", "look around", "look at the sword", "look sword"
    private static string Look(string[] args)
    {
        var target = args.Length > 0 && args[0].Equals("at", StringComparison.OrdinalIgnoreCase)
            ? string.Join(' ', args.Skip(1))
            : string.Join(' ', args);

        return target.Length == 0 || target.Equals("around", StringComparison.OrdinalIgnoreCase)
            ? "looks around."
            : $"looks at {target}.";
    }

    /// <summary>What a command is aimed at, when it has to exist for the command to do anything.</summary>
    public static string? TargetOf(string commandName, string[] args)
    {
        if (commandName is not ("look" or "examine" or "read" or "consider" or "equip" or "eat" or "drink"))
            return null;

        var words = args.Length > 0 && args[0].Equals("at", StringComparison.OrdinalIgnoreCase) ? args.Skip(1) : args;
        var target = string.Join(' ', words);
        return target.Length == 0 || target.Equals("around", StringComparison.OrdinalIgnoreCase) ? null : target;
    }

    // Something in the room, in the hands or among the room's details has that name
    private static bool Exists(CommandContext context, string target)
    {
        var wanted = target.ToLowerInvariant();
        bool Matches(string? name) => name is not null && name.Length > 0 && name.ToLowerInvariant().Contains(wanted);

        if (context.CreateContext(context.PlayerId).FindItem(target, context.PlayerId) is not null)
            return true;

        var room = context.GetCurrentRoom();
        if (room is null)
            return false;
        if (room.Details.Keys.Any(k => Matches(k) || wanted.Contains(k.ToLowerInvariant())))
            return true;

        foreach (var id in context.State.Containers.GetContents(room.Id))
        {
            if (id == context.PlayerId || context.State.Objects?.Get<IMudObject>(id) is not { } obj)
                continue;

            if (Matches(obj.Name))
                return true;
            if (obj is ILiving living && (Matches(living.ShortDescription) || living.Aliases.Any(Matches)))
                return true;
            if (obj is IItem item && (Matches(item.ShortDescription) || item.Aliases.Any(Matches)))
                return true;
        }

        return false;
    }

    /// <summary>The emote others see for a local command from a room or an item ("buy bread").</summary>
    public static string DescribeLocal(string command, string[] args)
    {
        var what = string.Join(' ', args);
        var phrase = command switch
        {
            "quest" => "studies the bounties.",
            "spells" => "studies the sky spells.",
            "cast" => args.Length == 0 ? "casts a spell." : $"casts {what}.",
            _ => null
        };

        return phrase ?? (args.Length == 0 ? $"{command}s." : $"{command}s {what}.");
    }

    /// <summary>Tell the livings in the player's room what the player just did.</summary>
    public static async Task AnnounceAsync(CommandContext context, ICommand command, string[] args)
    {
        if (Describe(command.Name, args) is not { } emote)
            return;

        // A command that found nothing to act on did not happen
        if (TargetOf(command.Name, args) is { } target && !Exists(context, target))
            return;

        await AnnounceAsync(context, emote);
    }

    public static async Task AnnounceAsync(CommandContext context, string emote)
    {
        var roomId = context.GetPlayerLocation();
        if (roomId is null)
            return;

        await context.TriggerRoomEventAsync(new RoomEvent
        {
            Type = RoomEventType.Emote,
            ActorId = context.PlayerId,
            ActorName = context.Session.PlayerName ?? "Someone",
            Message = emote
        }, roomId);
    }
}
