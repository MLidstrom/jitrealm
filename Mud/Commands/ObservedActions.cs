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
            "look" => args.Length == 0 ? "looks around." : $"looks at {what}.",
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
