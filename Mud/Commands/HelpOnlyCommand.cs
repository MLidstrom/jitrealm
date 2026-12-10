namespace JitRealm.Mud.Commands;

/// <summary>
/// Help text for a command that the server or game loop handles itself (quit, password, sshkey).
/// It is listed by help but never executed through the registry.
/// </summary>
public sealed class HelpOnlyCommand(string name, IReadOnlyList<string> aliases, string usage, string description, string category) : ICommand
{
    public string Name => name;
    public IReadOnlyList<string> Aliases => aliases;
    public string Usage => usage;
    public string Description => description;
    public string Category => category;
    public bool IsWizardOnly => false;

    public Task ExecuteAsync(CommandContext context, string[] args) =>
        throw new InvalidOperationException($"'{name}' is handled by the server, not the command registry.");
}
