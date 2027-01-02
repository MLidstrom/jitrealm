namespace JitRealm.Mud.Network.Web;

public sealed record WebExit(string Direction);

public sealed record WebPresent(string Id, string Kind, string Name, bool ProperName, string? Note);

public sealed record WebRoom(string Name, string Description, string? Sky, IReadOnlyList<WebExit> Exits, IReadOnlyList<WebPresent> Present);

public sealed record WebItem(string Id, string Name, int Stack, bool Equipped, string? Slot, bool CanUse, string? Consume, string Icon);

public sealed record WebPlayer(
    string Name, string? Title, int Level, int Xp, int Hp, int MaxHp, bool Away, bool IsWizard,
    IReadOnlyList<WebItem> Inventory, string Coins, int? XpNext = null,
    bool Adventure = true);

public sealed record WebOpponent(string Name, int Hp, int MaxHp);

public sealed record WebCombat(WebOpponent Opponent);

public sealed record WebPlace(string Id, string Name, int? X, int? Y, int? Z);

/// <summary><see cref="Links"/> holds pairs of place ids that a visible exit joins.</summary>
public sealed record WebMap(string Current, IReadOnlyList<WebPlace> Places, IReadOnlyList<string[]> Links);

public sealed record WebFriend(string Name, string? Place);

public sealed record WebParty(string Leader, IReadOnlyList<string> Members);

public sealed record WebReputation(string Title, int Score);

/// <summary>Friends who are online and where, the player's group, and how the village sees them.</summary>
public sealed record WebSocial(IReadOnlyList<WebFriend> FriendsOnline, WebParty? Party, WebReputation? Reputation);

public sealed record WebState(WebRoom? Room, WebPlayer? Player, WebCombat? Combat, WebMap? Map, WebSocial? Social = null);

/// <summary>
/// What a browser is told about its player's surroundings. Called on the game loop only. The room
/// comes from <see cref="RoomView"/> and nowhere else, so that hidden exits stay hidden.
/// </summary>
public static class WebStateBuilder
{
    public static WebState Build(WorldState state, WebSession session)
    {
        if (session.PlayerId is not { } playerId)
            return new WebState(null, null, null, null);

        var room = state.Containers.GetContainer(playerId) is { } roomId ? state.Objects!.Get<IRoom>(roomId) : null;
        return new WebState(
            room is null ? null : Room(state, room, playerId),
            Player(state, session, playerId),
            Combat(state, playerId),
            room is null ? null : Map(state, playerId, room),
            SocialOf(state, session, playerId));
    }

    private static WebSocial SocialOf(WorldState state, WebSession session, string playerId)
    {
        var own = state.CreateContext(playerId).State;
        var friends = new List<WebFriend>();
        foreach (var name in Mud.Social.NameList.Get(own, Mud.Commands.Social.FriendsCommand.Key).OrderBy(n => n, StringComparer.OrdinalIgnoreCase))
        {
            if (state.Sessions.GetByPlayerName(name) is not { IsConnected: true, PlayerId: { } friendId } friend)
                continue;
            var roomId = state.Containers.GetContainer(friendId);
            friends.Add(new WebFriend(friend.PlayerName ?? name, roomId is null ? null : state.Objects!.Get<IRoom>(roomId)?.Name));
        }

        WebParty? party = null;
        if (state.Parties.PartyOf(playerId) is { } group)
        {
            string NameOf(string id) => state.Sessions.GetByPlayerId(id)?.PlayerName ?? id;
            party = new WebParty(NameOf(group.LeaderId), group.Members.Select(NameOf).ToList());
        }

        var standing = session.PlayerName is { } own_name ? state.Reputation?.Cached(own_name) : null;
        return new WebSocial(friends, party, standing is null ? null : new WebReputation(standing.Title, standing.Score));
    }

    private static WebRoom Room(WorldState state, IRoom room, string playerId)
    {
        var view = RoomView.Of(state, room, playerId);
        return new WebRoom(
            view.Name,
            view.Description,
            view.Sky,
            view.Exits.Select(e => new WebExit(e)).ToList(),
            view.Present.Select(p => new WebPresent(p.Id, p.Kind.ToString().ToLowerInvariant(), p.Name, p.IsProperName, p.Note)).ToList());
    }

    private static WebPlayer? Player(WorldState state, WebSession session, string playerId)
    {
        if (state.Objects!.Get<IPlayer>(playerId) is not { } player)
            return null;

        var equipped = state.Equipment.GetAllEquipped(playerId).ToDictionary(e => e.Value, e => e.Key);
        var items = new List<WebItem>();
        foreach (var id in state.Containers.GetContents(playerId).Concat(equipped.Keys).Distinct().ToList())
        {
            // Coins are told as a sum
            if (state.Objects.Get<IItem>(id) is not { } item || item is ICoin)
                continue;

            var slot = equipped.TryGetValue(id, out var where) ? where.ToString() : null;
            items.Add(new WebItem(
                id,
                item.ShortDescription,
                item is IStackable stack ? stack.Amount : 1,
                slot is not null,
                slot,
                item is IUsable and not IConsumable,
                item is IConsumable consumable ? consumable.ConsumptionType.ToString().ToLowerInvariant() : null,
                Icon(item)));
        }

        var own = state.CreateContext(playerId).State;
        var title = own.Get<string>("profile_title");
        return new WebPlayer(
            session.PlayerName ?? player.PlayerName,
            string.IsNullOrEmpty(title) ? null : title,
            player.Level,
            player.Experience,
            player.HP,
            player.MaxHP,
            Social.AwayStatus.IsAway(own),
            session.IsWizard,
            items,
            CoinHelper.FormatWealth(state, playerId),
            (player as IHasLevelGoal)?.NextLevelExperience,
            state.AdventureEnabled);
    }

    // The client makes a file name of it, so only a plain name is passed on
    private static string Icon(IItem item) =>
        item is IHasIcon { IconKey: { Length: > 0 and <= 40 } key } && key.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_')
            ? key
            : item switch
            {
                IWeapon => "weapon",
                IArmor { Slot: EquipmentSlot.OffHand } => "shield",
                IEquippable { Slot: EquipmentSlot.Ring1 or EquipmentSlot.Ring2 } => "ring",
                IArmor => "armor",
                IConsumable { ConsumptionType: ConsumptionType.Drink } => "drink",
                IConsumable => "food",
                IReadable => "book",
                _ => "item"
            };

    private static WebCombat? Combat(WorldState state, string playerId) =>
        state.Combat.GetCombatTarget(playerId) is { } targetId && state.Objects!.Get<ILiving>(targetId) is { } target
            ? new WebCombat(new WebOpponent(target.Name, target.HP, target.MaxHP))
            : null;

    /// <summary>The blueprints of the rooms the player has stood in, in the player's own state, so that they are saved with the account.</summary>
    public const string VisitedKey = "map_visited";

    // Only the rooms the player has stood in: the map gives nothing away. Their names and exits are
    // those of the world as it is now, so a room that is gone is left out.
    private static WebMap Map(WorldState state, string playerId, IRoom room)
    {
        var own = state.CreateContext(playerId).State;
        var current = RoomMap.Blueprint(room.Id);
        var visited = own.Get<List<string>>(VisitedKey) ?? new List<string>();
        if (!visited.Contains(current, StringComparer.OrdinalIgnoreCase))
        {
            visited = [.. visited, current];
            own.Set(VisitedKey, visited);
        }

        var rooms = new Dictionary<string, IRoom>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in visited)
        {
            if ((id.Equals(current, StringComparison.OrdinalIgnoreCase) ? room : state.Objects!.Get<IRoom>(id)) is { } known)
                rooms[id] = known;
        }

        var places = state.StartRoomId is { } start ? state.MapFor(start).Places : null;
        return new WebMap(current, rooms
            .OrderBy(r => r.Key, StringComparer.Ordinal)
            .Select(r => places is not null && places.TryGetValue(r.Key, out var at)
                ? new WebPlace(r.Key, r.Value.Name, at.X, at.Y, at.Z)
                : new WebPlace(r.Key, r.Value.Name, null, null, null))
            .ToList(),
            Links(rooms));
    }

    // Only visible exits between rooms that have both been visited, each pair once
    private static List<string[]> Links(Dictionary<string, IRoom> rooms) => rooms
        .SelectMany(from => from.Value.Exits
            .Where(e => !from.Value.HiddenExits.Contains(e.Key))
            .Select(e => RoomMap.Blueprint(e.Value))
            .Select(to => rooms.Keys.FirstOrDefault(id => id.Equals(to, StringComparison.OrdinalIgnoreCase)))
            .OfType<string>()
            .Where(to => to != from.Key)
            .Select(to => string.CompareOrdinal(from.Key, to) < 0 ? (A: from.Key, B: to) : (A: to, B: from.Key)))
        .Distinct()
        .OrderBy(link => link.A, StringComparer.Ordinal)
        .ThenBy(link => link.B, StringComparer.Ordinal)
        .Select(link => new[] { link.A, link.B })
        .ToList();
}
