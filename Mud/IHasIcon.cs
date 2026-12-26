namespace JitRealm.Mud;

/// <summary>An item with a small picture of its own in the graphical client.</summary>
public interface IHasIcon : IMudObject
{
    /// <summary>
    /// The name of the icon, such as <c>lantern</c>: small letters, digits and underscores.
    /// Empty gives the usual one for its sort.
    /// </summary>
    string IconKey { get; }
}
