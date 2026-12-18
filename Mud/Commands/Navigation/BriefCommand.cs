namespace JitRealm.Mud.Commands.Navigation;

/// <summary>
/// Whether walking into a room shows all of it or only its name, exits and who is there. It is kept in
/// the player's own state. <c>look</c> always shows everything.
/// </summary>
public static class BriefMode
{
    public const string Key = "brief";

    public static bool IsOn(IReadOnlyStateStore state) => state.Get<bool>(Key);

    public static void Set(IStateStore state, bool on)
    {
        if (on) state.Set(Key, true);
        else state.Remove(Key);
    }
}

/// <summary>Show only the short form of a room when walking into it.</summary>
public sealed class BriefCommand : CommandBase
{
    public override string Name => "brief";
    public override string Usage => "brief [on|off]";
    public override string Description => "Show only the name, exits and who is there when you walk into a room";
    public override string Category => "Navigation";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        var on = args.Length == 0 || args[0].Equals("on", StringComparison.OrdinalIgnoreCase);
        if (args.Length > 0 && !on && !args[0].Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            context.Output($"Usage: {Usage}");
            return Task.CompletedTask;
        }

        BriefMode.Set(context.CreateContext(context.PlayerId).State, on);
        context.Output(on
            ? "Brief mode is on: when you walk into a room you see only its name, exits and who is there. 'look' shows all of it."
            : "Brief mode is off: you see the whole room when you walk into it.");
        return Task.CompletedTask;
    }
}

/// <summary>Show the whole room when walking into it, which is how it is until the player chooses <c>brief</c>.</summary>
public sealed class VerboseCommand : CommandBase
{
    public override string Name => "verbose";
    public override string Usage => "verbose";
    public override string Description => "Show the whole room when you walk into it (the opposite of brief)";
    public override string Category => "Navigation";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        BriefMode.Set(context.CreateContext(context.PlayerId).State, false);
        context.Output("Brief mode is off: you see the whole room when you walk into it.");
        return Task.CompletedTask;
    }
}
