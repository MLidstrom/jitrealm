namespace JitRealm.Mud;

/// <summary>
/// A room built in the room editor (<c>tools/RoomEditor</c>): a floor material for every cell and
/// walls that stand on the edges between cells, each side with a material of its own. The floor plan
/// still says where furniture, doors and spots are. Only plain types, as for <see cref="IHasFloorPlan"/>.
/// </summary>
public interface IHasRoomDesign : IHasFloorPlan
{
    /// <summary>Character of <see cref="FloorPaint"/> to a floor material of the material library.</summary>
    IReadOnlyDictionary<char, string> FloorMaterials { get; }

    /// <summary>One string per row, as wide as the plan. A space is a cell without floor.</summary>
    IReadOnlyList<string> FloorPaint { get; }

    /// <summary>
    /// The walls. <c>Side</c> is "n" (the north edge of the cell) or "w" (its west edge); x may equal
    /// the width for "w" and y the height for "n". <c>Near</c> is the material of the face towards the
    /// cell, <c>Far</c> of the other face. <c>Opening</c> is "" (solid), "door" or "window".
    /// </summary>
    IReadOnlyList<(int X, int Y, string Side, string Near, string Far, string Opening)> Walls { get; }
}
