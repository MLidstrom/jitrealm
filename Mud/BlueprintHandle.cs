namespace JitRealm.Mud;

using System.Reflection;
using System.Runtime.Loader;

/// <summary>
/// Holds a compiled blueprint: the assembly, type, and metadata.
/// Shared by all instances created from this blueprint.
/// </summary>
public sealed class BlueprintHandle
{
    public required string BlueprintId { get; init; }
    /// <summary>Null for a blueprint in std/, whose assembly belongs to the base class library.</summary>
    public required AssemblyLoadContext? Alc { get; init; }
    public required Assembly Assembly { get; init; }
    public required Type ObjectType { get; init; }
    public required DateTime SourceMtime { get; init; }
    public required string SourceHash { get; init; }

    private int _nextCloneNumber = 1;

    /// <summary>
    /// Gets the next unique clone number for this blueprint.
    /// </summary>
    public int GetNextCloneNumber() => Interlocked.Increment(ref _nextCloneNumber) - 1;

    /// <summary>
    /// Mark a clone number as taken, for an instance restored with its old ID.
    /// </summary>
    public void Reserve(int cloneNumber) => _nextCloneNumber = Math.Max(_nextCloneNumber, cloneNumber + 1);

    /// <summary>
    /// Take over the counters of the version being replaced, so new clones do not reuse IDs.
    /// </summary>
    public void ContinueFrom(BlueprintHandle previous)
    {
        _nextCloneNumber = previous._nextCloneNumber;
        InstanceCount = previous.InstanceCount;
    }

    /// <summary>
    /// Count of active instances using this blueprint.
    /// When zero, blueprint can be safely unloaded.
    /// </summary>
    public int InstanceCount { get; set; }
}
