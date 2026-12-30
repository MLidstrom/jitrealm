namespace JitRealm.Mud;

/// <summary>
/// A room that has a floor plan and so a scene in the graphical client. Only plain types, so the
/// sandbox needs no exceptions. The plan is read and checked by <see cref="Spatial.FloorPlanReader"/>;
/// a plan with a fault gives the room no scene (the room works as before) and wizards are told why.
/// </summary>
public interface IHasFloorPlan : IRoom
{
    /// <summary>
    /// One string per row, all of the same length. A room of the world is 15 by 15, walls included
    /// (checked by a test); the reader itself accepts at most 32 by 32.
    /// </summary>
    IReadOnlyList<string> FloorPlan { get; }

    /// <summary>Character to the name of a tile in <c>World/data/tiles.json</c>.</summary>
    IReadOnlyDictionary<char, string> Legend { get; }

    /// <summary>Character to the name of an exit: the door that leads there.</summary>
    IReadOnlyDictionary<char, string> Doors { get; }

    /// <summary>
    /// Character to the blueprint that stands there (an NPC or an item), or to <c>start</c>, the
    /// place where someone who arrives without a door is put.
    /// </summary>
    IReadOnlyDictionary<char, string> Spots { get; }

    /// <summary>
    /// The flat things (height 0, such as rugs): the tile, the upper left cell it covers, and whether it
    /// is turned a quarter. They are listed apart from the plan so that other things can stand on them.
    /// Where two overlap, the later one lies on top.
    /// </summary>
    IReadOnlyList<(string Tile, int X, int Y, bool Turned)> FlatThings => [];

    /// <summary>
    /// The way things face, "n", "e", "s" or "w", by the tile and the upper left cell it covers. A
    /// thing that is not listed faces the way its place on the plan implies. An NPC's spot can be listed by
    /// its blueprint; otherwise the NPC faces the door, or the middle of a room with several.
    /// </summary>
    IReadOnlyList<(string Tile, int X, int Y, string Facing)> Facings => [];
}
