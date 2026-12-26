namespace JitRealm.Mud;

/// <summary>Something with a figure or picture of its own in the graphical client.</summary>
public interface IHasSprite : IMudObject
{
    /// <summary>The name of the sprite, such as <c>cat</c>. Empty gives the usual one for its sort.</summary>
    string SpriteKey { get; }
}
