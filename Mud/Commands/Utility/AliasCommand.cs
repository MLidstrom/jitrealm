using JitRealm.Mud.Social;

namespace JitRealm.Mud.Commands.Utility;

/// <summary>Make, show and list your own short words for commands.</summary>
public sealed class AliasCommand : CommandBase
{
    private readonly CommandRegistry _registry;

    public AliasCommand(CommandRegistry registry) => _registry = registry;

    public override string Name => "alias";
    public override string Usage => "alias [<name> [<text>]]";
    public override string Description =>
        "Make a short word for a command, e.g. alias gac get all from corpse. What you type after it comes last, or where $* stands";
    public override string Category => "Utility";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        var state = context.CreateContext(context.PlayerId).State;

        if (args.Length == 0)
        {
            var all = PlayerAliases.Get(state);
            if (all.Count == 0)
            {
                context.Output($"You have no aliases. Make one with: {Usage}");
                return Task.CompletedTask;
            }

            context.Output("Your aliases:");
            foreach (var (name, text) in all.OrderBy(p => p.Key))
                context.Output($"  {name} = {text}");
            return Task.CompletedTask;
        }

        if (args.Length == 1)
        {
            context.Output(PlayerAliases.Get(state).TryGetValue(args[0].ToLowerInvariant(), out var existing)
                ? $"{args[0].ToLowerInvariant()} = {existing}"
                : $"You have no alias '{args[0]}'.");
            return Task.CompletedTask;
        }

        var key = args[0].ToLowerInvariant();
        var result = PlayerAliases.Set(state, _registry, key, JoinArgs(args, 1), out var cleaned);
        context.Output(result switch
        {
            AliasResult.Ok => $"Alias set: {key} = {cleaned}",
            AliasResult.BadName => $"An alias name is 1 to {PlayerAliases.MaxNameLength} letters or digits.",
            AliasResult.IsCommand => $"'{key}' is a command already, so it cannot be an alias.",
            AliasResult.BadText => $"An alias is at most {PlayerAliases.MaxTextLength} characters and cannot run alias, unalias, password, sshkey or quit.",
            _ => $"You have {PlayerAliases.MaxCount} aliases already. Remove one with: unalias <name>"
        });
        return Task.CompletedTask;
    }
}

/// <summary>Remove one of your aliases.</summary>
public sealed class UnaliasCommand : CommandBase
{
    public override string Name => "unalias";
    public override string Usage => "unalias <name>";
    public override string Description => "Remove one of your aliases";
    public override string Category => "Utility";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (!RequireArgs(context, args, 1)) return Task.CompletedTask;

        var removed = PlayerAliases.Remove(context.CreateContext(context.PlayerId).State, args[0]);
        context.Output(removed ? $"Alias removed: {args[0].ToLowerInvariant()}" : $"You have no alias '{args[0]}'.");
        return Task.CompletedTask;
    }
}
