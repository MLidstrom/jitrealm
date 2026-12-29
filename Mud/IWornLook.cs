namespace JitRealm.Mud;

/// <summary>Something to wear that is seen on the figure in the graphical client.</summary>
public interface IWornLook : IEquippable
{
    /// <summary>
    /// The garment and its colours with the words of <c>World/data/looks.json</c>, such as <c>straw_hat/straw/red</c>.
    /// Where on the body it is drawn is said there. A value that is not in the list is not drawn.
    /// </summary>
    string WornLook { get; }
}
