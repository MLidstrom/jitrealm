namespace JitRealm.Mud.AI;

/// <summary>
/// A living that knows who is kin to it. Each entry names another living by its blueprint
/// (<c>npcs/villager_tom.cs</c>) and says what that one is to this living: "father", "mother",
/// "daughter", "son", "husband", "wife", "brother", "sister". The words people use for a relative
/// (father, dad, papa) are worked out from the role, and a living that is addressed with one of them
/// by that relative knows it is meant. Declare it on one side only when you want only that side to
/// use the words: Lily lists Tom as her "father", so Tom answers "Father"; Tom lists Lily as his
/// "daughter", so Lily answers "daughter".
/// </summary>
public interface IHasRelations
{
    /// <summary>Who is kin to this living, as (blueprint path, role), the role being what that one is to this living.</summary>
    IReadOnlyList<(string Blueprint, string Role)> Relations { get; }
}
