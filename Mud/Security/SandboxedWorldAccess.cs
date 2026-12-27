namespace JitRealm.Mud.Security;

/// <summary>
/// Sandboxed implementation of world access that wraps WorldState
/// but only exposes safe, read-only operations.
/// </summary>
public sealed class SandboxedWorldAccess : ISandboxedWorldAccess
{
    private readonly WorldState _state;
    private readonly IClock _clock;

    public SandboxedWorldAccess(WorldState state, IClock clock)
    {
        _state = state;
        _clock = clock;
    }

    public T? GetObject<T>(string id) where T : class, IMudObject
    {
        return _state.Objects?.Get<T>(id);
    }

    public IEnumerable<string> ListObjectIds()
    {
        return _state.Objects?.ListLoadedIds() ?? Enumerable.Empty<string>();
    }

    public bool AdventureEnabled => _state.AdventureEnabled;

    public int GetVillageDiscountPercent(string playerId)
    {
        if (_state.Reputation is not { } reputation) return 0;
        if (_state.Objects?.Get<IPlayer>(playerId) is not { } player) return 0;
        return Social.ReputationService.DiscountPercent(reputation.Cached(player.PlayerName));
    }

    public IReadOnlyCollection<string> GetRoomContents(string roomId)
    {
        return _state.Containers.GetContents(roomId);
    }

    public string? GetObjectLocation(string objectId)
    {
        return _state.Containers.GetContainer(objectId);
    }

    public IEnumerable<string> GetPlayersInRoom(string roomId)
    {
        // Get all sessions and check which players are in this room
        var sessions = _state.Sessions.GetSessionsInRoom(roomId, _state.Containers.GetContainer);
        foreach (var session in sessions)
        {
            if (session.PlayerName is not null)
            {
                yield return session.PlayerName;
            }
        }
    }

    public DateTimeOffset Now => _clock.Now;

    public IReadOnlyDictionary<EquipmentSlot, string> GetEquipment(string livingId)
    {
        return _state.Equipment.GetAllEquipped(livingId);
    }

    public string? GetEquippedInSlot(string livingId, EquipmentSlot slot)
    {
        return _state.Equipment.GetEquipped(livingId, slot);
    }

    public IReadOnlyStateStore? GetStateStore(string objectId)
    {
        var store = _state.Objects?.GetStateStore(objectId);
        return store is null ? null : new ReadOnlyStateStore(store);
    }

    public T? GetDaemon<T>(string daemonId) where T : class, IDaemon
    {
        return _state.Daemons.Get<T>(daemonId);
    }

    public IDaemon? GetDaemon(string daemonId)
    {
        return _state.Daemons.Get(daemonId);
    }

    public IEnumerable<string> ListDaemonIds()
    {
        return _state.Daemons.ListDaemonIds();
    }
}
