namespace JitRealm.Mud.AI;

/// <summary>
/// Store for ephemeral, short-term working memory entries.
/// Entries have a TTL and are filtered by expiration time on read.
/// </summary>
public interface INpcWorkingMemoryStore
{
    /// <summary>
    /// Add a working memory entry.
    /// </summary>
    Task AddAsync(NpcWorkingMemoryEntry entry, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get recent working memory entries for an NPC, newest first.
    /// Only returns entries that have not expired.
    /// </summary>
    Task<IReadOnlyList<NpcWorkingMemoryEntry>> GetRecentAsync(string npcId, int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clear all working memory entries for an NPC.
    /// </summary>
    Task ClearAsync(string npcId, CancellationToken cancellationToken = default);

    /// <summary>Delete the entries whose time has run out. Returns how many.</summary>
    Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// A single working memory entry — ephemeral short-term context for an NPC.
/// </summary>
public sealed record NpcWorkingMemoryEntry(
    string NpcId,
    string EventType,    // "observed", "action"
    string Content,      // human-readable description
    string? ActorName,   // for observed events: who did it
    string? RoomId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt);
