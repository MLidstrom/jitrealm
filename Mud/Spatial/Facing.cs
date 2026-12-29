namespace JitRealm.Mud.Spatial;

/// <summary>
/// The way a thing on a floor plan faces: "s", "w", "n" or "e", in that order a quarter turn at a
/// time. North is up on the plan. A tile says which way it faces as its size is written
/// (<see cref="TileInfo.Facing"/>); a quarter turn from that swaps its width and depth.
/// </summary>
public static class Facing
{
    private const string Order = "swne";

    /// <summary>The four ways, a quarter turn at a time.</summary>
    public static IReadOnlyList<string> All { get; } = ["s", "w", "n", "e"];

    public static string Opposite(string facing) => All[(Index(facing) + 2) % 4];

    /// <summary>The cell next to one, on the side a thing there faces.</summary>
    public static (int X, int Y) Beside((int X, int Y) cell, string facing) => facing switch
    {
        "s" => (cell.X, cell.Y + 1),
        "w" => (cell.X - 1, cell.Y),
        "n" => (cell.X, cell.Y - 1),
        _ => (cell.X + 1, cell.Y)
    };

    /// <summary>The way that leads most nearly there, so many cells off; null when that is here.</summary>
    public static string? Toward(int dx, int dy) =>
        (dx, dy) == (0, 0) ? null : Math.Abs(dx) >= Math.Abs(dy) ? dx < 0 ? "w" : "e" : dy < 0 ? "n" : "s";

    public static bool IsValid(string? facing) => facing is { Length: 1 } && Order.Contains(facing[0]);

    /// <summary>The number a client gets: 0 south, 1 west, 2 north, 3 east.</summary>
    public static int Index(string facing) => Order.IndexOf(facing[0]);

    /// <summary>Whether a thing that faces this way takes up depth by width instead of width by depth.</summary>
    public static bool Turned(TileInfo tile, string facing) => (Index(facing) - Index(tile.Facing)) % 2 != 0;

    /// <summary>The way a thing faces when nothing but its place on the plan says so.</summary>
    public static string Default(TileInfo tile, bool turned) =>
        !turned ? tile.Facing : tile.Facing switch { "s" => "e", "e" => "s", "w" => "n", _ => "w" };
}
