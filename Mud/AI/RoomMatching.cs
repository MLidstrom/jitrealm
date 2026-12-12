namespace JitRealm.Mud.AI;

/// <summary>
/// How well a room answers to a place named in a plan step ("tavern", "the general store").
/// Rooms are known by name, aliases, file name and path, as in the patrol code of the world library.
/// </summary>
public static class RoomMatching
{
    /// <summary>
    /// 4: the name or an alias is the place; 3: the file name is; 2: the name or an alias contains it;
    /// 1: the path contains it; 0: not at all.
    /// </summary>
    public static int Score(IRoom room, string roomId, string place)
    {
        const StringComparison ignoreCase = StringComparison.OrdinalIgnoreCase;
        place = place.Trim();
        if (place.Length == 0)
            return 0;

        var name = room.Name ?? "";
        if (name.Equals(place, ignoreCase) || room.Aliases.Any(a => a.Equals(place, ignoreCase)))
            return 4;

        var path = roomId.Split('#')[0];
        var file = path[(path.LastIndexOf('/') + 1)..];
        if (file.EndsWith(".cs", ignoreCase))
            file = file[..^3];
        if (file.Equals(place.Replace(' ', '_'), ignoreCase))
            return 3;

        if (name.Contains(place, ignoreCase) || room.Aliases.Any(a => a.Contains(place, ignoreCase)))
            return 2;

        return path.Contains(place, ignoreCase) ? 1 : 0;
    }
}
