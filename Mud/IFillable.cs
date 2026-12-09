namespace JitRealm.Mud;

/// <summary>
/// An item that can hold something, such as a bucket. Another object fills it through this
/// interface because world code cannot write to another object's state.
/// </summary>
public interface IFillable : IMudObject
{
    bool IsFull { get; }

    void Fill();
}
