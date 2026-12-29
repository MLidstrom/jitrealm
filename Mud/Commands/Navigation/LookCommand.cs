namespace JitRealm.Mud.Commands.Navigation;

/// <summary>
/// Look at the current room or examine a specific target.
/// </summary>
public class LookCommand : CommandBase
{
    public override string Name => "look";
    public override IReadOnlyList<string> Aliases => new[] { "l" };
    public override string Usage => "look [at <target>]";
    public override string Description => "Look at your surroundings or examine something";
    public override string Category => "Navigation";

    public override async Task ExecuteAsync(CommandContext context, string[] args)
    {
        if (args.Length == 0)
        {
            await LookAtRoomAsync(context);
        }
        else
        {
            // "look at X" or "look X"
            var target = args[0].Equals("at", StringComparison.OrdinalIgnoreCase) && args.Length > 1
                ? string.Join(" ", args.Skip(1))
                : string.Join(" ", args);
            await LookAtTargetAsync(context, target);
        }
    }

    /// <summary>
    /// The look after walking into a room: all of it, or the short form (name, exits, who is there)
    /// for a player who has chosen <c>brief</c>. Used by <c>go</c>, <c>flee</c>, <c>join</c> and <c>goto</c>.
    /// </summary>
    public static Task ArrivalAsync(CommandContext context)
    {
        var brief = BriefMode.IsOn(context.CreateContext(context.PlayerId).State);
        return new LookCommand().LookAtRoomAsync(context, brief);
    }

    private async Task LookAtRoomAsync(CommandContext context, bool brief = false)
    {
        var room = context.GetCurrentRoom();
        if (room is null)
        {
            // Try to load the room
            var roomId = context.GetPlayerLocation();
            if (roomId is null)
            {
                context.Output("You are nowhere.");
                return;
            }
            room = await context.State.Objects!.LoadAsync<IRoom>(roomId, context.State);
        }

        var view = RoomView.Of(context.State, room, context.PlayerId);
        var fmt = context.Session.Formatter;
        context.Output("");
        context.Output(fmt.FormatRoomName(view.Name));
        if (!brief)
        {
            context.Output(fmt.FormatRoomDescription(view.Description));
            if (view.Sky is not null)
                context.Output(fmt.FormatRoomDescription(view.Sky));
        }
        if (view.Exits.Count > 0)
            context.Output(fmt.FormatExits(view.Exits.ToList()));

        var players = view.Present.Where(e => e.Kind == RoomViewKind.Player)
            .Select(e => e.Note is null ? e.Name : $"{e.Name} ({e.Note})")
            .ToList();
        if (players.Count > 0)
            context.Output(fmt.FormatPlayersHere(players));

        var others = RoomView.Group(view.Present.Where(e => e.Kind != RoomViewKind.Player)
            .Select(e => (e.Note is { } note && e.IsProperName ? $"{e.Name} ({note})" : e.Name, e.IsProperName))).ToList();
        if (others.Count > 0)
            context.Output(fmt.FormatObjectsHere(string.Join(", ", others)));
    }

    private Task LookAtTargetAsync(CommandContext context, string target)
    {
        var room = context.GetCurrentRoom();
        if (room is null)
        {
            context.Output("You are nowhere.");
            return Task.CompletedTask;
        }

        var normalizedTarget = target.ToLowerInvariant();

        // Check for self-reference
        if (normalizedTarget is "me" or "self" or "myself")
        {
            LookAtSelf(context);
            return Task.CompletedTask;
        }

        // Check room details. A detail of that very name goes first: "barrel" contains "bar",
        // and "tablet" contains "table"
        foreach (var (keyword, description) in room.Details
                     .OrderByDescending(d => d.Key.Equals(normalizedTarget, StringComparison.OrdinalIgnoreCase)))
        {
            if (keyword.ToLowerInvariant().Contains(normalizedTarget) ||
                normalizedTarget.Contains(keyword.ToLowerInvariant()))
            {
                context.Output(description);
                return Task.CompletedTask;
            }
        }

        // Check items in inventory
        var ctx = context.CreateContext(context.PlayerId);
        var itemId = ctx.FindItem(target, context.PlayerId);
        if (itemId is not null)
        {
            var item = context.State.Objects!.Get<IItem>(itemId);
            if (item is not null)
            {
                // Check item details first
                foreach (var (keyword, description) in item.Details)
                {
                    if (keyword.ToLowerInvariant().Contains(normalizedTarget) ||
                        normalizedTarget.Contains(keyword.ToLowerInvariant()))
                    {
                        context.Output(description);
                        return Task.CompletedTask;
                    }
                }
                // Fall back to item description
                context.Output(item.Description);
                return Task.CompletedTask;
            }
        }

        // Check all objects in room by name and aliases
        var contents = context.State.Containers.GetContents(room.Id);
        foreach (var objId in contents)
        {
            if (objId == context.PlayerId) continue;

            var obj = context.State.Objects!.Get<IMudObject>(objId);
            if (obj is null) continue;

            // Check if name matches
            bool matches = obj.Name.ToLowerInvariant().Contains(normalizedTarget);

            // For IItem, also check aliases and ShortDescription
            if (!matches && obj is IItem itemObj)
            {
                foreach (var alias in itemObj.Aliases)
                {
                    if (alias.ToLowerInvariant().Contains(normalizedTarget) ||
                        normalizedTarget.Contains(alias.ToLowerInvariant()))
                    {
                        matches = true;
                        break;
                    }
                }
                if (!matches && itemObj.ShortDescription.ToLowerInvariant().Contains(normalizedTarget))
                {
                    matches = true;
                }
            }

            // For ILiving, also check aliases (e.g., "barnaby" for shopkeeper)
            if (!matches && obj is ILiving livingObj)
            {
                foreach (var alias in livingObj.Aliases)
                {
                    if (alias.ToLowerInvariant().Contains(normalizedTarget) ||
                        normalizedTarget.Contains(alias.ToLowerInvariant()))
                    {
                        matches = true;
                        break;
                    }
                }
            }

            if (matches)
            {
                // Check object details first
                foreach (var (keyword, description) in obj.Details)
                {
                    if (keyword.ToLowerInvariant().Contains(normalizedTarget) ||
                        normalizedTarget.Contains(keyword.ToLowerInvariant()))
                    {
                        context.Output(description);
                        return Task.CompletedTask;
                    }
                }
                // For items, show description
                if (obj is IItem item)
                {
                    context.Output(item.Description);
                    return Task.CompletedTask;
                }
                // For livings, show their description, HP, and inventory
                if (obj is ILiving living)
                {
                    // A wizard has no level and no HP to speak of (nobody can hurt them): they look as when they look at themselves
                    var isWizard = living is IPlayer && context.State.Sessions.GetByPlayerId(objId)?.IsWizard == true;
                    var description = living.Description;
                    if (isWizard && living is IPlayer wizardPlayer)
                        description = description.Replace($"the level {wizardPlayer.Level} adventurer", "the Wizard");
                    // How a player looks stands before what they have written about themselves; NPCs have it in their description
                    if (living is IPlayer && context.State.Looks.Describe(living) is { } looks)
                        description = description.Split('\n', 2) is [var who, var own] ? $"{who}\n{Grammar.Capitalize(looks)}.\n{own}" : $"{description}\n{Grammar.Capitalize(looks)}.";
                    context.Output(description);
                    if (!isWizard)
                        context.Output($"  HP: {living.HP}/{living.MaxHP}");
                    ShowWorn(context, living);

                    // Show what they're carrying
                    var inventory = context.State.Containers.GetContents(objId).Where(id => !context.State.Equipment.IsEquipped(id));
                    var carriedItems = new List<string>();
                    foreach (var carriedItemId in inventory)
                    {
                        var carriedItem = context.State.Objects?.Get<IItem>(carriedItemId);
                        if (carriedItem is not null)
                        {
                            carriedItems.Add(carriedItem.ShortDescription);
                        }
                    }
                    if (carriedItems.Count > 0)
                    {
                        var formatted = ItemFormatter.FormatGroupedList(carriedItems);
                        context.Output($"  Carrying: {formatted}");
                    }

                    return Task.CompletedTask;
                }
                context.Output($"You see {obj.Name}.");
                return Task.CompletedTask;
            }
        }

        // A door or a window in the walls of the room, when nothing in it says more about it
        if (normalizedTarget is "door" or "window" &&
            context.State.FloorPlans.Check(room)?.Plan is { } plan &&
            plan.ShownWalls(room.HiddenExits).Any(w => w.Opening == normalizedTarget))
        {
            context.Output(normalizedTarget == "door"
                ? "A door of dark planks, held together by iron bands, in a frame of stone."
                : "A narrow arched window with small panes set in lead.");
            return Task.CompletedTask;
        }

        context.Output($"You don't see '{target}' here.");
        return Task.CompletedTask;
    }

    private void LookAtSelf(CommandContext context)
    {
        var player = context.GetPlayer();
        if (player is null)
        {
            context.Output("You examine yourself but feel strangely disconnected.");
            return;
        }

        var playerName = context.Session.PlayerName ?? "Unknown";
        if (context.IsWizard)
        {
            context.Output($"{playerName} the Wizard.");
            context.Output("  You radiate an aura of power and knowledge.");
        }
        else
        {
            context.Output($"{playerName} the level {player.Level} adventurer.");
            context.Output($"  HP: {player.HP}/{player.MaxHP}");
            context.Output($"  Experience: {player.Experience}");
        }

        if (context.State.Looks.Describe(player) is { } looks)
            context.Output($"  You are {looks}.");
        ShowWorn(context, player);
    }

    private static void ShowWorn(CommandContext context, IMudObject who)
    {
        var (wearing, holding) = context.State.Looks.Worn(context.State, who);
        if (wearing.Count > 0)
            context.Output($"  Wearing: {Grammar.JoinList(wearing)}");
        if (holding.Count > 0)
            context.Output($"  Holding: {Grammar.JoinList(holding)}");
    }
}
