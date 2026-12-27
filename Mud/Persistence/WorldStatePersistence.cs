using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Network;
using JitRealm.Mud.Players;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Persistence;

/// <summary>
/// Service for saving and loading complete world state.
/// Coordinates between WorldState, ObjectManager, and the persistence provider.
/// </summary>
public sealed class WorldStatePersistence
{
    private readonly IPersistenceProvider _provider;
    private readonly IClock _clock;

    // Set while the save file holds something that is not in the world and exists nowhere else
    private bool _copyOwed;

    public WorldStatePersistence(IPersistenceProvider provider, IClock? clock = null)
    {
        _provider = provider;
        _clock = clock ?? new SystemClock();
    }

    /// <summary>
    /// Save the current world state with session data.
    /// </summary>
    public async Task SaveAsync(WorldState state, ISession? session = null)
    {
        if (state.Objects is null)
            throw new InvalidOperationException("ObjectManager not initialized");

        var data = new WorldSaveData
        {
            Version = WorldSaveData.CurrentVersion,
            SavedAt = _clock.Now,

            Session = session?.PlayerId is not null && session.PlayerName is not null
                ? new SessionSaveData
                {
                    PlayerId = session.PlayerId,
                    PlayerName = session.PlayerName
                }
                : null,

            Instances = state.Objects.ExportInstances(),

            Containers = new ContainerSaveData
            {
                Contents = state.Containers.ToSerializable()
            },

            Equipment = new EquipmentSaveData
            {
                Equipment = state.Equipment.ToSerializable()
            }
        };

        // Throws if the copy cannot be made, and then the file stays as it is
        if (_copyOwed && await _provider.ExistsAsync())
            KeepCopy();

        await _provider.SaveAsync(data);
    }

    /// <summary>
    /// Load world state from storage.
    /// Returns true if state was loaded, false if no saved state exists.
    /// If session is provided, restores the player association.
    /// A save file that cannot be read in full is copied aside before anything can overwrite it.
    /// </summary>
    public async Task<bool> LoadAsync(WorldState state, ISession? session = null)
    {
        try
        {
            return await RestoreAsync(state, session);
        }
        catch
        {
            KeepUnreadSave();
            throw;
        }
    }

    private async Task<bool> RestoreAsync(WorldState state, ISession? session)
    {
        if (state.Objects is null)
            throw new InvalidOperationException("ObjectManager not initialized");

        var data = await _provider.LoadAsync();
        if (data is null)
            return false;

        // Validate version
        if (data.Version > WorldSaveData.CurrentVersion)
        {
            throw new InvalidOperationException(
                $"Save file version {data.Version} is newer than supported version {WorldSaveData.CurrentVersion}");
        }

        data = Upgrade(data);

        // The registry holds the objects that are about to be replaced
        var daemons = state.Daemons.ListDaemonIds()
            .Select(id => state.Daemons.GetInstanceId(id)!)
            .ToList();

        // Clear existing state
        state.Daemons.Clear();
        state.Objects.ClearAll(state);
        state.Containers.FromSerializable(null);
        state.Equipment.FromSerializable(null);

        int lost;
        try
        {
            // Restore instances (includes player world objects)
            lost = await state.Objects.RestoreInstancesAsync(data.Instances, state);

            // Restore container registry
            state.Containers.FromSerializable(data.Containers?.Contents);

            // Restore equipment registry
            state.Equipment.FromSerializable(data.Equipment?.Equipment);
        }
        finally
        {
            // Register the restored daemons, and load again any that the save does not have
            foreach (var blueprintId in daemons)
                await state.LoadDaemonAsync(blueprintId);
        }

        RemoveAbsentPlayers(state);
        if (!state.AdventureEnabled)
            state.RemoveAdventureFromRooms();

        // The next save would be without them
        if (lost > 0)
        {
            Log.For("Persistence").LogError("{Count} object(s) in the save file could not be restored", lost);
            KeepUnreadSave();
        }

        // Restore session data if session provided
        if (session is not null && data.Session is not null)
        {
            session.PlayerId = data.Session.PlayerId;
            session.PlayerName = data.Session.PlayerName;
        }

        return true;
    }

    // Players come back from their own files when they log in. One who was in when the world was
    // saved would otherwise be left standing there with a second copy of everything they carried.
    private static void RemoveAbsentPlayers(WorldState state)
    {
        var absent = state.Objects!.ListInstanceIds()
            .Where(id => state.Objects.Get<IPlayer>(id) is not null && state.Sessions.GetByPlayerId(id) is null)
            .ToList();

        var inventory = new PlayerInventory(state);
        foreach (var playerId in absent)
        {
            inventory.Remove(playerId);
            state.Containers.Remove(playerId);
            state.Objects.Destruct(playerId, state);
        }
    }

    private void KeepUnreadSave()
    {
        _copyOwed = true;
        try
        {
            KeepCopy();
        }
        catch (Exception ex)
        {
            Log.For("Persistence").LogError(ex, "Could not copy the save file. It is not overwritten until a copy can be made.");
        }
    }

    private void KeepCopy()
    {
        var copy = _provider.KeepCopy();
        _copyOwed = false;
        Log.For("Persistence").LogWarning("The save file was not loaded in full. A copy is kept as {Path}", copy);
    }

    /// <summary>
    /// Bring a save file from an older version up to the current format.
    /// </summary>
    private static WorldSaveData Upgrade(WorldSaveData data)
    {
        if (data.Version < WorldSaveData.CurrentVersion)
        {
            Log.For("Persistence").LogInformation("Loading a version {Version} save file; it is written as version {Current} next time",
                data.Version, WorldSaveData.CurrentVersion);
        }

        // A change of format that older files need converting for goes here, oldest first.
        // So far none does: what newer versions added is optional.
        return data;
    }

    /// <summary>
    /// Check if saved state exists.
    /// </summary>
    public Task<bool> ExistsAsync() => _provider.ExistsAsync();

    /// <summary>
    /// Delete saved state.
    /// </summary>
    public Task DeleteAsync() => _provider.DeleteAsync();
}
