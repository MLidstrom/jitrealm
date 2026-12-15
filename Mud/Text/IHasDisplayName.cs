namespace JitRealm.Mud;

/// <summary>
/// What an object is called in running text. Implemented by the base classes of livings and items;
/// <see cref="Names"/> turns it into "the goblin", "a rusty sword" or "Lily".
/// </summary>
public interface IHasDisplayName
{
    /// <summary>The generic kind without an article: "young woman", "goblin", "rusty sword".</summary>
    string BareName { get; }

    /// <summary>The proper name ("Lily", "Tom", "Zerg"), or null for creatures and things that only have a kind.</summary>
    string? ProperName { get; }
}
