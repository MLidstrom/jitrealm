namespace JitRealm.Mud.Security;

/// <summary>
/// World access for world code. It narrows what world code is handed, but the objects and
/// daemons it returns are the live ones, so it is not a security boundary (SECURITY.md).
/// Provides queries without exposing ObjectManager, SessionManager, or raw schedulers.
/// This is the sandboxed replacement for direct WorldState access.
/// </summary>
public interface ISandboxedWorldAccess
{
    /// <summary>
    /// Gets the live object with this ID; call only its own methods.
    /// </summary>
    /// <typeparam name="T">The type to cast to (must implement IMudObject).</typeparam>
    /// <param name="id">The object ID.</param>
    /// <returns>The object or null if not found.</returns>
    T? GetObject<T>(string id) where T : class, IMudObject;

    /// <summary>
    /// Lists all loaded object IDs.
    /// </summary>
    IEnumerable<string> ListObjectIds();

    /// <summary>
    /// The discount in percent (0, 5 or 10) the village's shops give a player, from their reputation.
    /// Never negative: no one pays more because of it. 0 for anyone who is not a logged-in player.
    /// </summary>
    int GetVillageDiscountPercent(string playerId);

    /// <summary>
    /// Whether the adventure layer is on. False in a peaceful game: no fighting, bounties or spells.
    /// </summary>
    bool AdventureEnabled { get; }

    /// <summary>
    /// Gets the contents of a room (object IDs contained in the room).
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <returns>Collection of object IDs in the room.</returns>
    IReadOnlyCollection<string> GetRoomContents(string roomId);

    /// <summary>
    /// Gets the location (container ID) of an object.
    /// </summary>
    /// <param name="objectId">The object ID.</param>
    /// <returns>The container ID or null if not in a container.</returns>
    string? GetObjectLocation(string objectId);

    /// <summary>
    /// Gets the IDs of players currently in a room.
    /// </summary>
    /// <param name="roomId">The room ID.</param>
    /// <returns>Enumerable of player IDs in the room.</returns>
    IEnumerable<string> GetPlayersInRoom(string roomId);

    /// <summary>
    /// Gets the current time.
    /// </summary>
    DateTimeOffset Now { get; }

    /// <summary>
    /// Gets all equipped items for a living being.
    /// </summary>
    /// <param name="livingId">The living's object ID.</param>
    /// <returns>Dictionary of slot to item ID.</returns>
    IReadOnlyDictionary<EquipmentSlot, string> GetEquipment(string livingId);

    /// <summary>
    /// Gets the item equipped in a specific slot.
    /// </summary>
    /// <param name="livingId">The living's object ID.</param>
    /// <param name="slot">The equipment slot.</param>
    /// <returns>The item ID or null if nothing equipped.</returns>
    string? GetEquippedInSlot(string livingId, EquipmentSlot slot);

    /// <summary>
    /// Gets a read-only view of an object's state.
    /// World code can read other objects' state but not change it; changes go through
    /// the object's own interface (e.g. <see cref="IFillable"/>) or the IMudContext coin methods.
    /// </summary>
    /// <param name="objectId">The object ID.</param>
    /// <returns>The state view or null if object not found.</returns>
    IReadOnlyStateStore? GetStateStore(string objectId);

    /// <summary>
    /// Gets a daemon by its ID.
    /// Daemons are singleton service objects providing shared game systems.
    /// </summary>
    /// <typeparam name="T">The expected daemon type (must implement IDaemon).</typeparam>
    /// <param name="daemonId">The daemon ID (e.g., "TIME_D", "WEATHER_D").</param>
    /// <returns>The daemon or null if not found.</returns>
    T? GetDaemon<T>(string daemonId) where T : class, IDaemon;

    /// <summary>
    /// Gets a daemon by its ID (non-generic version).
    /// </summary>
    /// <param name="daemonId">The daemon ID.</param>
    /// <returns>The daemon or null if not found.</returns>
    IDaemon? GetDaemon(string daemonId);

    /// <summary>
    /// Lists all registered daemon IDs.
    /// </summary>
    IEnumerable<string> ListDaemonIds();
}
