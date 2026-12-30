using System.Text.RegularExpressions;
using JitRealm.Mud.AI;

namespace JitRealm.Mud.Spatial;

/// <summary>Someone, or the cells of something, in a room with a floor plan.</summary>
public sealed record RoomTarget(string? LivingId, IReadOnlyList<(int X, int Y)> Cells);

/// <summary>
/// Finds what words are about in a room: "the tavern door", "her father", "the bench where Tom sits". Knows
/// livings, items, furniture, doors that are not hidden and windows.
/// </summary>
public static class RoomTargets
{
    // Other words for the tiles of tiles.json
    private static readonly Dictionary<string, string[]> TileWords = new()
    {
        ["fireplace"] = ["fireplace", "fire", "hearth", "flames"],
        ["bar"] = ["bar", "counter"],
        ["bookshelf"] = ["bookshelf", "bookshelves", "shelf", "shelves", "bookcase", "books"],
        ["torch_wall"] = ["torch", "torches"],
        ["lantern_post"] = ["lantern post", "lantern", "lamp"],
        ["signpost"] = ["signpost", "sign"],
        ["barrel"] = ["barrel", "barrels"],
        ["tree"] = ["tree", "trees"],
        ["bench"] = ["bench", "benches"],
        ["anvil"] = ["anvil"]
    };

    private sealed record Found(int Index, int Rank, string? LivingId, List<List<(int X, int Y)>> Places);

    /// <summary>What the words name first, or null. Of several alike it is the one closest to what else they name, or else to the actor.</summary>
    public static RoomTarget? Find(WorldState state, string roomId, string actorId, string words)
    {
        if (state.Positions.PlanOf(roomId) is not { } plan || state.Positions.Get(actorId) is not { } at)
            return null;

        var found = Livings(state, roomId, actorId, words)
            .Concat(Items(state, roomId, words))
            .Concat(Things(plan, words))
            .Concat(WaysOut(state, roomId, plan, words))
            .OrderBy(f => f.Index).ThenBy(f => f.Rank).ToList();
        if (found.Count == 0)
            return null;

        var first = found[0];
        var hints = found.Skip(1).Where(f => f.Index > first.Index).Take(1).SelectMany(f => f.Places).SelectMany(p => p).ToList();
        if (hints.Count == 0)
            hints = [(at.X, at.Y)];
        var place = first.Places.MinBy(p => p.Min(c => hints.Min(h => Math.Abs(c.X - h.X) + Math.Abs(c.Y - h.Y))))!;
        return new RoomTarget(first.LivingId, place);
    }

    private static int IndexOf(string words, string name)
    {
        var match = Regex.Match(words, $@"(?<!\w){Regex.Escape(name)}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success ? match.Index : -1;
    }

    private static int FirstOf(string words, IEnumerable<string> names) =>
        names.Select(n => Grammar.StripArticle(n)).Where(n => n.Length >= 2).Select(n => IndexOf(words, n)).Where(i => i >= 0).DefaultIfEmpty(-1).Min();

    private static IEnumerable<Found> Livings(WorldState state, string roomId, string actorId, string words)
    {
        var kin = state.Objects?.Get<IMudObject>(actorId) is IHasRelations relations ? relations.Relations : [];
        foreach (var id in state.Containers.GetContents(roomId).ToList())
        {
            if (id == actorId || state.Objects?.Get<IMudObject>(id) is not ILiving living || state.Positions.Get(id) is not { } at)
                continue;
            var names = state.Sessions.GetByPlayerId(id) is { } session
                ? [session.PlayerName ?? ""]
                : living.Aliases.Append(living.Name)
                    .Concat(kin.Where(k => id == k.Blueprint || id.StartsWith(k.Blueprint + "#", StringComparison.OrdinalIgnoreCase)).SelectMany(k => Relatives.WordsFor(k.Role)));
            if (FirstOf(words, names) is >= 0 and var index)
                yield return new Found(index, 0, id, [[(at.X, at.Y)]]);
        }
    }

    private static IEnumerable<Found> Items(WorldState state, string roomId, string words)
    {
        foreach (var id in state.Containers.GetContents(roomId).ToList())
            if (state.Objects?.Get<IMudObject>(id) is IItem item && FirstOf(words, item.Aliases.Append(item.Name)) is >= 0 and var index
                && state.Positions.Get(id) is { } at)
                yield return new Found(index, 1, null, [[(at.X, at.Y)]]);
    }

    private static IEnumerable<Found> Things(ReadPlan plan, string words) =>
        from thing in plan.Things.Concat(plan.FlatThings).GroupBy(t => t.Tile)
        let index = FirstOf(words, TileWords.GetValueOrDefault(thing.Key) ?? [thing.Key.Replace('_', ' '), thing.Key.Replace('_', ' ') + "s"])
        where index >= 0
        select new Found(index, 2, null, thing.Select(t =>
            Enumerable.Range(0, t.Width * t.Depth).Select(i => (t.X + i % t.Width, t.Y + i / t.Width)).ToList()).ToList());

    private static IEnumerable<Found> WaysOut(WorldState state, string roomId, ReadPlan plan, string words)
    {
        if (state.Objects?.Get<IRoom>(roomId) is not { } room)
            yield break;

        var doors = plan.Doors.Where(d => !room.HiddenExits.Contains(d.Exit)).ToList();
        var named = false;
        foreach (var door in doors)
        {
            var names = new List<string> { door.Exit };
            if (room.Exits.GetValueOrDefault(door.Exit) is { } to && state.Objects.Get<IRoom>(to) is { } there)
                // The Dragon Inn is "the inn" as well
                names.AddRange(there.Aliases.Append(there.Name).Append(there.Name.Split(' ')[^1]));
            if (FirstOf(words, names) is not (>= 0 and var index))
                continue;
            named = true;
            yield return new Found(index, 3, null, [[(door.X, door.Y)]]);
        }

        // "The tavern door" is that one; "the door" the nearest
        if (!named && doors.Count > 0 && FirstOf(words, ["door", "doors", "doorway", "entrance", "exit", "threshold"]) is >= 0 and var any)
            yield return new Found(any, 3, null, doors.Select(d => new List<(int, int)> { (d.X, d.Y) }).ToList());

        var windows = plan.ShownWalls(room.HiddenExits).Where(w => w.Opening == "window").Select(w => new List<(int, int)> { (w.X, w.Y) }).ToList();
        if (windows.Count > 0 && FirstOf(words, ["window", "windows"]) is >= 0 and var pane)
            yield return new Found(pane, 3, null, windows);
    }
}
