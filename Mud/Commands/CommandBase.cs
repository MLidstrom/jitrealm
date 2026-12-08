namespace JitRealm.Mud.Commands;

/// <summary>
/// Abstract base class for commands providing common functionality.
/// </summary>
public abstract class CommandBase : ICommand
{
    public abstract string Name { get; }

    public virtual IReadOnlyList<string> Aliases => Array.Empty<string>();

    public abstract string Usage { get; }

    public abstract string Description { get; }

    public abstract string Category { get; }

    public virtual bool IsWizardOnly => false;

    public abstract Task ExecuteAsync(CommandContext context, string[] args);

    /// <summary>
    /// Helper to require a minimum number of arguments.
    /// </summary>
    protected bool RequireArgs(CommandContext context, string[] args, int minCount, string? customUsage = null)
    {
        if (args.Length >= minCount) return true;

        context.Output($"Usage: {customUsage ?? Usage}");
        return false;
    }

    /// <summary>
    /// Join arguments starting from an index into a single string.
    /// </summary>
    protected static string JoinArgs(string[] args, int startIndex = 0)
    {
        if (startIndex >= args.Length) return "";
        return string.Join(" ", args.Skip(startIndex));
    }

    /// <summary>
    /// Split an optional quantity prefix from an item reference.
    /// E.g., ["5", "gold", "coins"] -> (5, "gold coins"), ["sword"] -> (null, "sword").
    /// Zero and negative quantities are returned so that callers can reject them.
    /// </summary>
    protected static (int? Quantity, string ItemName) ParseQuantityAndName(string[] args)
    {
        if (args.Length >= 2 && int.TryParse(args[0], out var quantity))
            return (quantity, string.Join(" ", args.Skip(1)));

        return (null, string.Join(" ", args));
    }
}
