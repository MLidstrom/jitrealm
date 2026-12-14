namespace JitRealm.Mud;

/// <summary>
/// A room with a hall of fame board. The <c>fame</c> command is a local command of such a room: it shows in
/// <c>help</c> and works only there. Any room can have one by implementing this.
/// </summary>
public interface IHallOfFame : IRoom
{
}
