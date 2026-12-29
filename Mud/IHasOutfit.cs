namespace JitRealm.Mud;

/// <summary>
/// Someone who comes into the world with clothes that are items. They are made and put on once, by
/// <see cref="WorldState.DressAsync"/>: what has been given away since does not come back.
/// </summary>
public interface IHasOutfit : IMudObject
{
    /// <summary>The blueprint of each item and the colour it has (its state <c>colour</c>), such as <c>straw/brown</c>.</summary>
    IReadOnlyList<(string Blueprint, string Colour)> Outfit { get; }
}
