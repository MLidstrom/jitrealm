namespace JitRealm.Mud;

/// <summary>A person who is put together from parts in the graphical client.</summary>
public interface IHasAppearance : IMudObject
{
    /// <summary>
    /// The body, hair and plain clothes as one line, with the words of <c>World/data/looks.json</c>:
    /// <c>woman_normal;skin=tan;face=1;hair=braid/auburn;top=shirt/linen;bottom=skirt/blue;feet=boots/leather</c>.
    /// What is left out or unknown is as in the default there. Headgear and the like are items, not part of this.
    /// </summary>
    string? Appearance { get; }
}
