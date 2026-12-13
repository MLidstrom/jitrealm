namespace JitRealm.Mud;

/// <summary>
/// A living that is part of the village and cannot be attacked: the shopkeeper, the innkeeper,
/// Lily and Tom. Monsters and animals do not have it. <c>NPCBase</c> has it, so a new friendly NPC
/// is protected by default.
/// </summary>
public interface IPeaceful : ILiving
{
}
