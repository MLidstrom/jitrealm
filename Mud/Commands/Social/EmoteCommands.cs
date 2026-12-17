using JitRealm.Mud;

namespace JitRealm.Mud.Commands.Social;

/// <summary>
/// Base class for predefined emote commands.
/// </summary>
public abstract class PredefinedEmoteCommand : CommandBase
{
    public override string Category => "Social";

    /// <summary>
    /// The emote without the one doing it, as a template (e.g., "$vbow gracefully.").
    /// </summary>
    protected abstract string EmoteAction { get; }

    /// <summary>
    /// Optional targeted emote, where $s is who is named (e.g., "$vbow to $s.").
    /// </summary>
    protected virtual string? TargetedEmote => null;

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        var roomId = context.GetPlayerLocation();
        if (roomId is null)
        {
            context.Output("You're not in a room.");
            return;
        }

        // The room sees it, a named one as aimed at them, and the livings can react
        if (args.Length > 0 && TargetedEmote is not null)
            await AtAsync(context, roomId, JoinArgs(args), TargetedEmote);
        else
            Mentions.Perform(context, roomId, EmoteAction, null);
    }

    private static async Task AtAsync(CommandContext context, string roomId, string typed, string emote)
    {
        var self = typed.Equals("me", StringComparison.OrdinalIgnoreCase)
            || typed.Equals("myself", StringComparison.OrdinalIgnoreCase)
            || typed.Equals(context.Session.PlayerName, StringComparison.OrdinalIgnoreCase);
        if (self)
        {
            Mentions.Perform(context, roomId, emote.Replace("$s", "themself"), null,
                ownTemplate: "$N " + emote.Replace("$s", "yourself"));
            return;
        }

        var target = LivingFinder.InRoom(context.State, roomId, typed, excludeId: context.PlayerId);
        if (target is not null)
            Mentions.PerformAt(context, roomId, emote.Replace("$s", "$t"), target);
        else
            Mentions.Perform(context, roomId, emote, typed);
    }
}

/// <summary>
/// Bow gracefully.
/// </summary>
public class BowCommand : PredefinedEmoteCommand
{
    public override string Name => "bow";
    public override string Usage => "bow [target]";
    public override string Description => "Bow gracefully";
    protected override string EmoteAction => "$vbow gracefully.";
    protected override string TargetedEmote => "$vbow to $s.";
}

/// <summary>
/// Wave cheerfully.
/// </summary>
public class WaveCommand : PredefinedEmoteCommand
{
    public override string Name => "wave";
    public override string Usage => "wave [target]";
    public override string Description => "Wave cheerfully";
    protected override string EmoteAction => "$vwave cheerfully.";
    protected override string TargetedEmote => "$vwave at $s.";
}

/// <summary>
/// Laugh heartily.
/// </summary>
public class LaughCommand : PredefinedEmoteCommand
{
    public override string Name => "laugh";
    public override IReadOnlyList<string> Aliases => new[] { "lol" };
    public override string Usage => "laugh [target]";
    public override string Description => "Laugh heartily";
    protected override string EmoteAction => "$vlaugh heartily.";
    protected override string TargetedEmote => "$vlaugh at $s.";
}

/// <summary>
/// Smile warmly.
/// </summary>
public class SmileCommand : PredefinedEmoteCommand
{
    public override string Name => "smile";
    public override IReadOnlyList<string> Aliases => new[] { "grin" };
    public override string Usage => "smile [target]";
    public override string Description => "Smile warmly";
    protected override string EmoteAction => "$vsmile warmly.";
    protected override string TargetedEmote => "$vsmile at $s.";
}

/// <summary>
/// Nod in agreement.
/// </summary>
public class NodCommand : PredefinedEmoteCommand
{
    public override string Name => "nod";
    public override string Usage => "nod [target]";
    public override string Description => "Nod in agreement";
    protected override string EmoteAction => "$vnod.";
    protected override string TargetedEmote => "$vnod at $s.";
}

/// <summary>
/// Shake head.
/// </summary>
public class ShakeCommand : PredefinedEmoteCommand
{
    public override string Name => "shake";
    public override string Usage => "shake";
    public override string Description => "Shake your head";
    protected override string EmoteAction => "$vshake $p head.";
}

/// <summary>
/// Shrug shoulders.
/// </summary>
public class ShrugCommand : PredefinedEmoteCommand
{
    public override string Name => "shrug";
    public override string Usage => "shrug";
    public override string Description => "Shrug your shoulders";
    protected override string EmoteAction => "$vshrug.";
}

/// <summary>
/// Sigh deeply.
/// </summary>
public class SighCommand : PredefinedEmoteCommand
{
    public override string Name => "sigh";
    public override string Usage => "sigh";
    public override string Description => "Sigh deeply";
    protected override string EmoteAction => "$vsigh deeply.";
}

/// <summary>
/// Cheer enthusiastically.
/// </summary>
public class CheerCommand : PredefinedEmoteCommand
{
    public override string Name => "cheer";
    public override string Usage => "cheer [target]";
    public override string Description => "Cheer enthusiastically";
    protected override string EmoteAction => "$vcheer enthusiastically!";
    protected override string TargetedEmote => "$vcheer for $s!";
}

/// <summary>
/// Think deeply.
/// </summary>
public class ThinkCommand : PredefinedEmoteCommand
{
    public override string Name => "think";
    public override IReadOnlyList<string> Aliases => new[] { "ponder" };
    public override string Usage => "think";
    public override string Description => "Think deeply";
    protected override string EmoteAction => "$vthink deeply.";
}

/// <summary>
/// Cry sadly.
/// </summary>
public class CryCommand : PredefinedEmoteCommand
{
    public override string Name => "cry";
    public override IReadOnlyList<string> Aliases => new[] { "sob" };
    public override string Usage => "cry";
    public override string Description => "Cry sadly";
    protected override string EmoteAction => "$vcry.";
}

/// <summary>
/// Dance happily.
/// </summary>
public class DanceCommand : PredefinedEmoteCommand
{
    public override string Name => "dance";
    public override string Usage => "dance [target]";
    public override string Description => "Dance happily";
    protected override string EmoteAction => "$vdance happily.";
    protected override string TargetedEmote => "$vdance with $s.";
}

/// <summary>
/// Yawn tiredly.
/// </summary>
public class YawnCommand : PredefinedEmoteCommand
{
    public override string Name => "yawn";
    public override string Usage => "yawn";
    public override string Description => "Yawn tiredly";
    protected override string EmoteAction => "$vyawn tiredly.";
}
