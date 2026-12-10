namespace JitRealm.Mud;

/// <summary>
/// A field whose value follows the object when its source file is reloaded, such as who an NPC is
/// talking with. Other fields start fresh from the new code. What must survive a restart belongs in
/// the state store instead.
/// </summary>
[AttributeUsage(AttributeTargets.Field)]
public sealed class KeepOnReloadAttribute : Attribute;
