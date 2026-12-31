using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Social;

/// <summary>Shared by <c>desc</c>, <c>title</c> and <c>bio</c>: show, set or clear one line of the player's profile.</summary>
public abstract class ProfileTextCommand : CommandBase
{
    protected abstract string Key { get; }
    protected abstract int MaxLength { get; }
    protected abstract string Label { get; }
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        var state = context.CreateContext(context.PlayerId).State;
        var text = JoinArgs(args).Trim();

        if (text.Length == 0)
        {
            var current = PlayerProfile.Get(state, Key);
            context.Output(current is null
                ? $"You have no {Label}. Set one with: {Usage}"
                : $"Your {Label}: {current}");
            return Task.CompletedTask;
        }

        if (text.Equals("clear", StringComparison.OrdinalIgnoreCase))
        {
            PlayerProfile.Set(state, Key, null);
            context.Output($"Your {Label} is cleared.");
            return Task.CompletedTask;
        }

        var cleaned = PlayerProfile.Clean(text, MaxLength);
        if (cleaned is null)
        {
            context.Output($"Usage: {Usage}");
            return Task.CompletedTask;
        }

        PlayerProfile.Set(state, Key, cleaned);
        context.Output(cleaned.Length < text.Length
            ? $"Your {Label} is set (shortened to {MaxLength} characters at most)."
            : $"Your {Label} is set.");
        return Task.CompletedTask;
    }
}

public sealed class DescCommand : ProfileTextCommand
{
    public override string Name => "desc";
    public override IReadOnlyList<string> Aliases => new[] { "describe" };
    public override string Usage => "desc [<text>|clear]";
    public override string Description => "Show, set or clear how others see you when they look at you";
    protected override string Key => PlayerProfile.DescriptionKey;
    protected override int MaxLength => PlayerProfile.MaxDescription;
    protected override string Label => "description";
}

public sealed class TitleCommand : ProfileTextCommand
{
    public override string Name => "title";
    public override string Usage => "title [<text>|clear]";
    public override string Description => "Show, set or clear the title shown after your name";
    protected override string Key => PlayerProfile.TitleKey;
    protected override int MaxLength => PlayerProfile.MaxTitle;
    protected override string Label => "title";
}

public sealed class BioCommand : ProfileTextCommand
{
    public override string Name => "bio";
    public override string Usage => "bio [<text>|clear]";
    public override string Description => "Show, set or clear your longer biography, shown by profile";
    protected override string Key => PlayerProfile.BioKey;
    protected override int MaxLength => PlayerProfile.MaxBio;
    protected override string Label => "bio";
}

/// <summary>Show a player's profile.</summary>
public sealed class ProfileCommand : CommandBase
{
    public override string Name => "profile";
    public override string Usage => "profile [<player>]";
    public override string Description => "Show the profile of a player who is online (default: yourself)";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        var name = args.Length == 0 ? context.Session.PlayerName : args[0];
        var session = args.Length == 0
            ? context.Session
            : context.State.Sessions.GetByPlayerName(args[0]);
        var playerId = session?.PlayerId;
        if (session is null || playerId is null || !session.IsConnected ||
            context.State.Objects?.Get<IPlayer>(playerId) is not { } player)
        {
            context.Output($"Player '{name}' is not online.");
            return Task.CompletedTask;
        }

        var state = context.CreateContext(playerId).State;
        var title = PlayerProfile.Get(state, PlayerProfile.TitleKey);
        var desc = PlayerProfile.Get(state, PlayerProfile.DescriptionKey);
        var bio = PlayerProfile.Get(state, PlayerProfile.BioKey);

        context.Output(title is null ? player.PlayerName : $"{player.PlayerName}, {title}");
        if (context.State.AdventureEnabled)
            context.Output($"Level {player.Level}{(session.IsWizard ? ", wizard" : "")}");
        else if (session.IsWizard)
            context.Output("Wizard");
        if (desc is not null) context.Output(desc);
        if (bio is not null) context.Output($"\n{bio}");
        return Task.CompletedTask;
    }
}

/// <summary>Stop hearing from a player.</summary>
public sealed class IgnoreCommand : CommandBase
{
    public override string Name => "ignore";
    public override string Usage => "ignore [<player>]";
    public override string Description => "Stop hearing a player's tells, speech and shouts; without a name, list who you ignore";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        var state = context.CreateContext(context.PlayerId).State;

        if (args.Length == 0)
        {
            var list = IgnoreList.Get(state);
            context.Output(list.Count == 0
                ? "You are not ignoring anyone."
                : "You are ignoring: " + string.Join(", ", list));
            return Task.CompletedTask;
        }

        var name = args[0];
        if (name.Equals(context.Session.PlayerName, StringComparison.OrdinalIgnoreCase))
        {
            context.Output("You cannot ignore yourself.");
            return Task.CompletedTask;
        }

        var target = context.State.Sessions.GetByPlayerName(name);
        if (target?.IsWizard == true)
        {
            context.Output("Wizards cannot be ignored. Use report if a wizard bothers you.");
            return Task.CompletedTask;
        }

        if (target is null && !NameList.IsValidName(name))
        {
            context.Output("A player name has 3 to 20 letters and digits.");
            return Task.CompletedTask;
        }

        context.Output(IgnoreList.Add(state, target?.PlayerName ?? name)
            ? $"You no longer hear {target?.PlayerName ?? name}. Use unignore to hear them again."
            : $"You are already ignoring {name}, or the list is full.");
        return Task.CompletedTask;
    }
}

/// <summary>Hear a player again.</summary>
public sealed class UnignoreCommand : CommandBase
{
    public override string Name => "unignore";
    public override string Usage => "unignore <player>";
    public override string Description => "Hear a player again";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return Task.CompletedTask;

        var state = context.CreateContext(context.PlayerId).State;
        context.Output(IgnoreList.Remove(state, args[0])
            ? $"You hear {args[0]} again."
            : $"You were not ignoring {args[0]}.");
        return Task.CompletedTask;
    }
}
