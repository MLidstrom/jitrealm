namespace JitRealm.Mud.Commands.Social;

/// <summary>Show or change what the player's own figure is made of. Headgear and the like are items, and not chosen here.</summary>
public sealed class AppearanceCommand : CommandBase
{
    public override string Name => "appearance";
    public override string Usage => "appearance [<part> [<choice> [<colour> [<second colour>]]]]";
    public override string Description => "Show or change your figure in the scene: body, skin, face, hair, beard and plain clothes";
    public override string Category => "Social";

    public override Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (context.State.Looks.Catalog is not { } catalog ||
            context.State.Looks.PersonOf(context.State.Objects?.Get<IMudObject>(context.PlayerId)) is not { } person)
        {
            context.Output("Your appearance cannot be changed.");
            return Task.CompletedTask;
        }

        if (args.Length == 0)
        {
            context.Output("Your appearance:");
            foreach (var part in LookCatalog.Keys)
                context.Output($"  {part,-7} {Words(person[part])}");
            context.Output("See what there is to choose from with: appearance <part>");
            return Task.CompletedTask;
        }

        var key = args[0].ToLowerInvariant();
        if (!LookCatalog.Keys.Contains(key))
        {
            context.Output($"You can change: {string.Join(", ", LookCatalog.Keys)}. Hats and other extras are things to wear.");
            return Task.CompletedTask;
        }

        // Names have underscores in the list, and people write spaces or hyphens
        var given = args.Skip(1).Select(a => a.ToLowerInvariant().Replace('-', '_')).ToList();
        if (given.Count > 1 && catalog.Choices(key).Contains($"{given[0]}_{given[1]}"))
        {
            given[0] = $"{given[0]}_{given[1]}";
            given.RemoveAt(1);
        }

        if (given.Count == 0 || !catalog.Choices(key).Contains(given[0]))
        {
            ShowChoices();
            return Task.CompletedTask;
        }

        // Colours that are not given stay as they were, and a colour that is new follows the first
        var (names, count) = catalog.ColoursOf(key, given[0]);
        var before = person[key].Split('/').Skip(1).ToList();
        for (var i = given.Count - 1; i < count; i++)
            given.Add(before.ElementAtOrDefault(i) ?? given.ElementAtOrDefault(1) ?? names.First());

        var value = string.Join('/', given);
        if (!catalog.Allows(key, value))
        {
            ShowChoices();
            return Task.CompletedTask;
        }

        var changed = new Dictionary<string, string>(person) { [key] = value };
        context.CreateContext(context.PlayerId).State.Set(Appearance.StateKey, Appearance.Write(changed));
        context.Output($"Your {key} is now: {Words(value)}.");
        if (context.State.Looks.WornBy(context.PlayerId).FirstOrDefault(w => w.Key == key).Item is { } over)
            context.Output($"It shows when you take off {Names.For(over, NameStyle.Definite)}.");
        return Task.CompletedTask;

        void ShowChoices()
        {
            context.Output($"Your {key}: {Words(person[key])}. To choose from: {string.Join(", ", catalog.Choices(key).Select(Words))}.");
            // The same colours whatever the choice, so the one that takes the most of them says it
            var most = catalog.Choices(key).Max(c => catalog.ColoursOf(key, c).Count);
            if (most > 0)
                context.Output($"Colours: {string.Join(", ", catalog.ColoursOf(key, catalog.Choices(key).First()).Names)}." +
                               (most > 1 ? " Some take a second colour." : ""));
        }
    }

    private static string Words(string value) => value.Replace('_', ' ').Replace("/", ", ");
}
