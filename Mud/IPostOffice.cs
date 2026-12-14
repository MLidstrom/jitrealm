namespace JitRealm.Mud;

/// <summary>
/// A room where letters can be sent and read. The <c>mail</c> command is a local command of such a room: it
/// shows in <c>help</c> and works only there. Any room can be made a post office by implementing this.
/// </summary>
public interface IPostOffice : IRoom
{
}
