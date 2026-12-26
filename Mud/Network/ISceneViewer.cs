namespace JitRealm.Mud.Network;

/// <summary>A session that shows the room as a scene, and so wants to know who says what.</summary>
public interface ISceneViewer
{
    void Bubble(string actorId, string text);
}
