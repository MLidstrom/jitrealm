using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using JitRealm.Mud.AI;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Network;
using JitRealm.Mud.Persistence;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud;

public sealed class WorldState
{
    private readonly IClock _clock;
    private NpcCommandExecutor? _npcCommandExecutor;

    public WorldState(IClock? clock = null)
    {
        _clock = clock ?? new SystemClock();
        Heartbeats = new HeartbeatScheduler(_clock);
        CallOuts = new CallOutScheduler(_clock);
        Containers.Left += TakeOff;
        FloorPlans = new Spatial.FloorPlans(() => Objects?.WorldRoot);
        Looks = new Looks(() => Objects?.WorldRoot, id => Equipment.GetAllEquipped(id).Values
            .Select(item => Objects?.Get<IWornLook>(item)).OfType<IWornLook>());
        Positions = new Spatial.PositionService(this);
        Walks = new Spatial.WalkService(this, _clock);
        Seats = new Spatial.SeatService(this);
        Gestures = new Social.Gestures(this);
    }

    /// <summary>Where the things in rooms with a floor plan are.</summary>
    public Spatial.PositionService Positions { get; }

    /// <summary>Those who are walking across a floor.</summary>
    public Spatial.WalkService Walks { get; }

    /// <summary>Who sits on which chair or bench.</summary>
    public Spatial.SeatService Seats { get; }

    /// <summary>Those who look or go somewhere because their words say so.</summary>
    public Social.Gestures Gestures { get; }

    /// <summary>The floor plans of the rooms that have one, and the tiles they use.</summary>
    public Spatial.FloorPlans FloorPlans { get; }

    /// <summary>How people look in the graphical client.</summary>
    public Looks Looks { get; }

    // Nothing stays worn or wielded once its wearer no longer has it, or two could use one sword
    private void TakeOff(string itemId, string holderId)
    {
        foreach (var (slot, equippedId) in Equipment.GetAllEquipped(holderId).ToList())
        {
            if (!string.Equals(equippedId, itemId, StringComparison.OrdinalIgnoreCase))
                continue;

            Equipment.Unequip(holderId, slot);

            try
            {
                Objects?.Get<IEquippable>(itemId)?.OnUnequip(holderId, CreateContext(itemId));
            }
            catch (Exception ex)
            {
                Log.For("Equipment").LogError(ex, "OnUnequip failed for {Item}", itemId);
            }
        }
    }

    /// <summary>
    /// Command executor for NPCs to issue player-like commands.
    /// </summary>
    public NpcCommandExecutor NpcCommands => _npcCommandExecutor ??= new NpcCommandExecutor(this, _clock);

    /// <summary>
    /// Optional LLM service for AI-powered NPCs.
    /// Set during server initialization if LLM is enabled.
    /// </summary>
    public ILlmService? LlmService { get; set; }

    /// <summary>
    /// Makes NPCs stop calling the LLM while nobody is logged in.
    /// </summary>
    public bool PauseLlmWithoutPlayers { get; set; }

    public AI.LlmReplyLimiter LlmReplies { get; } = new();

    /// <summary>What each NPC knows and thinks of each player.</summary>
    public AI.NpcPlayerSummaries Summaries => _summaries ??= new AI.NpcPlayerSummaries(this);
    private AI.NpcPlayerSummaries? _summaries;

    /// <summary>
    /// Optional persistent memory/goals system for NPCs and world knowledge.
    /// Set during server initialization if enabled.
    /// </summary>
    public NpcMemorySystem? MemorySystem { get; set; }

    /// <summary>
    /// Optional debug logger for LLM operations.
    /// Set during server initialization if debug logging is enabled.
    /// </summary>
    public LlmDebugLogger? LlmDebugger { get; set; }

    /// <summary>
    /// NPC trace manager for wizard debugging.
    /// Allows wizards to subscribe to real-time NPC decision events.
    /// </summary>
    public NpcTraceManager NpcTracer { get; } = new();

    /// <summary>
    /// Registry of goal evaluators for deterministic step completion.
    /// Evaluators check if goal steps are complete without needing LLM.
    /// </summary>
    public GoalEvaluatorRegistry GoalEvaluators { get; } = GoalEvaluatorRegistry.CreateDefault();

    /// <summary>
    /// The clock backing schedulers and time-based systems.
    /// Prefer reusing this clock instead of allocating new clocks per operation.
    /// </summary>
    public IClock Clock => _clock;

    public ObjectManager? Objects { get; set; }
    public ContainerRegistry Containers { get; } = new();
    public EquipmentRegistry Equipment { get; } = new();
    public CombatScheduler Combat { get; } = new();
    public MessageQueue Messages { get; } = new();

    /// <summary>The one way something that happens in a room reaches those in it.</summary>
    public RoomNotifier Notifier => _notifier ??= new RoomNotifier(this);
    private RoomNotifier? _notifier;

    /// <summary>Groups of players who play together (in memory).</summary>
    public JitRealm.Mud.Social.PartyService Parties { get; } = new();

    /// <summary>Who follows whom when they walk (in memory only).</summary>
    public JitRealm.Mud.Social.FollowService Follows { get; } = new();

    /// <summary>When each player last typed something (see <c>IdleMonitor</c>).</summary>
    public JitRealm.Mud.Social.PlayerActivity Activity { get; } = new();
    public HeartbeatScheduler Heartbeats { get; }
    public CallOutScheduler CallOuts { get; }
    public LoopMetrics Metrics { get; } = new();

    /// <summary>
    /// Session manager for multi-player mode.
    /// Each session has a PlayerId pointing to a cloned player world object.
    /// Player location is tracked via ContainerRegistry.
    /// </summary>
    public SessionManager Sessions { get; } = new();

    /// <summary>Memory, disk and database use; set when the game starts.</summary>
    public Diagnostics.UsageReport? Usage { get; set; }

    /// <summary>What each LLM NPC has seen, heard and done.</summary>
    public NpcHistory History => _history ??= new NpcHistory(this);
    private NpcHistory? _history;

    /// <summary>
    /// What NPCs have recently said and done (repetition filter).
    /// </summary>
    public NpcRecentActions NpcRecentActions => _recentActions ??= new NpcRecentActions(this);
    private NpcRecentActions? _recentActions;

    /// <summary>
    /// Registry for daemon singleton instances.
    /// Daemons are long-lived service objects providing shared game systems.
    /// </summary>
    public DaemonRegistry Daemons { get; } = new();

    /// <summary>
    /// Optional ban manager for player access control.
    /// Set during server initialization.
    /// </summary>
    public BanManager? BanManager { get; set; }

    /// <summary>Reports from players to the wizards. Null when not set up.</summary>
    public JitRealm.Mud.Social.ReportLog? Reports { get; set; }

    /// <summary>Letters between players. Null when there are no player accounts (single-player console).</summary>
    public JitRealm.Mud.Social.MailService? Mail { get; set; }

    /// <summary>The hall of fame board (multi-player server only).</summary>
    public JitRealm.Mud.Social.HallOfFame? Fame { get; set; }

    /// <summary>What the village thinks of players (multi-player server only).</summary>
    public JitRealm.Mud.Social.ReputationService? Reputation { get; set; }

    /// <summary>
    /// Optional persistence service for saving/loading world state.
    /// Set during server initialization.
    /// </summary>
    public WorldStatePersistence? Persistence { get; set; }

    /// <summary>
    /// Create a MudContext for a specific object.
    /// </summary>
    /// <param name="objectId">The object ID to create the context for</param>
    /// <param name="clock">The clock to use</param>
    /// <returns>A MudContext configured for the object</returns>
    public MudContext CreateContext(string objectId, IClock clock)
    {
        return new MudContext(this, clock, LlmService)
        {
            State = Objects?.GetStateStore(objectId) ?? new DictionaryStateStore(),
            CurrentObjectId = objectId,
            RoomId = Containers.GetContainer(objectId)
        };
    }

    /// <summary>
    /// Convenience overload using the world's default clock.
    /// </summary>
    public MudContext CreateContext(string objectId) => CreateContext(objectId, _clock);

    /// <summary>
    /// Create a MudContext with an explicit room override (used by internal driver logic).
    /// </summary>
    public MudContext CreateContext(string objectId, IClock clock, string? roomIdOverride)
    {
        return new MudContext(this, clock, LlmService)
        {
            State = Objects?.GetStateStore(objectId) ?? new DictionaryStateStore(),
            CurrentObjectId = objectId,
            RoomId = roomIdOverride ?? Containers.GetContainer(objectId)
        };
    }

    /// <summary>
    /// Load all daemons from the World/daemons/ directory.
    /// Daemons are singleton service objects that provide shared game systems.
    /// </summary>
    /// <param name="worldRoot">Path to the World directory.</param>
    /// <returns>Number of daemons loaded.</returns>
    public async Task<int> LoadDaemonsAsync(string worldRoot)
    {
        if (Objects is null)
            return 0;

        var daemonsDir = Path.Combine(worldRoot, "daemons");
        if (!Directory.Exists(daemonsDir))
        {
            // Create the directory if it doesn't exist
            Directory.CreateDirectory(daemonsDir);
            return 0;
        }

        int loaded = 0;
        var daemonFiles = Directory.GetFiles(daemonsDir, "*.cs", SearchOption.AllDirectories);

        foreach (var filePath in daemonFiles)
        {
            // Convert to relative path for blueprint ID
            var relativePath = Path.GetRelativePath(worldRoot, filePath)
                .Replace(Path.DirectorySeparatorChar, '/');

            if (await LoadDaemonAsync(relativePath))
                loaded++;
        }

        return loaded;
    }

    /// <summary>
    /// Load, register and initialize one daemon. Failures are logged.
    /// </summary>
    public async Task<bool> LoadDaemonAsync(string blueprintId)
    {
        try
        {
            // Load the daemon as a singleton
            var obj = await Objects!.LoadAsync<IMudObject>(blueprintId, this);

            if (obj is not IDaemon daemon)
            {
                Log.For("World").LogWarning("{Path} does not implement IDaemon", blueprintId);
                return false;
            }

            // Register in daemon registry
            Daemons.Register(daemon, obj.Id);

            // Initialize the daemon
            daemon.Initialize(CreateContext(obj.Id));

            Log.For("World").LogInformation("Loaded daemon: {DaemonId}", daemon.DaemonId);
            return true;
        }
        catch (Exception ex)
        {
            Log.For("World").LogError(ex, "Failed to load daemon from {Path}", blueprintId);
            return false;
        }
    }

    /// <summary>The room the world starts from; the room map has its origin there.</summary>
    public string? StartRoomId { get; set; }

    /// <summary>Questions to a wizard that wait for yes or no (a build that does not fit the room map).</summary>
    public JitRealm.Mud.Commands.PendingConfirmations Confirmations { get; } = new();

    /// <summary>
    /// The room map for the loaded rooms, with the origin at the start room. A room that cannot be
    /// reached from there (a separate area) gets a map of its own with the room at the origin.
    /// </summary>
    public RoomMap MapFor(string roomId)
    {
        IRoom? Room(string id) => Objects?.Get<IRoom>(id);
        if (StartRoomId is not null)
        {
            var global = RoomMap.Build(Room, StartRoomId);
            if (global.Places.ContainsKey(RoomMap.Blueprint(roomId)))
                return global;
        }

        return RoomMap.Build(Room, roomId);
    }

    /// <summary>
    /// Load every room that can be reached from <paramref name="startRoomId"/> through exits, hidden ones
    /// included. Rooms are otherwise loaded when someone first comes there, and PATHING_D only knows the
    /// rooms that are loaded, so on a world without a save an NPC could find "no path" to a room nobody
    /// had visited. A room that does not compile or load is logged and left out. Returns how many rooms
    /// are loaded.
    /// </summary>
    public async Task<int> LoadReachableRoomsAsync(string startRoomId)
    {
        if (Objects is null)
            return 0;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ObjectId.Normalize(startRoomId) };
        var queue = new Queue<string>(seen);
        var loaded = 0;

        while (queue.Count > 0)
        {
            var roomId = queue.Dequeue();
            IRoom room;
            try
            {
                room = await Objects.LoadAsync<IRoom>(roomId, this);
            }
            catch (Exception ex)
            {
                Log.For("World").LogWarning(ex, "Room {Room} could not be loaded for the map", roomId);
                continue;
            }

            loaded++;
            foreach (var target in room.Exits.Values)
            {
                var next = ObjectId.Normalize(target);
                if (seen.Add(next))
                    queue.Enqueue(next);
            }
        }

        return loaded;
    }

    /// <summary>
    /// Shutdown all daemons that implement IDaemonShutdown.
    /// Call this when the server is shutting down.
    /// </summary>
    public void ShutdownDaemons()
    {
        foreach (var daemon in Daemons.ListDaemons())
        {
            if (daemon is IDaemonShutdown shutdownDaemon)
            {
                try
                {
                    var instanceId = Daemons.GetInstanceId(daemon.DaemonId);
                    if (instanceId is not null)
                    {
                        var ctx = CreateContext(instanceId);
                        shutdownDaemon.Shutdown(ctx);
                    }
                }
                catch (Exception ex)
                {
                    Log.For("World").LogError(ex, "Error shutting down daemon {DaemonId}", daemon.DaemonId);
                }
            }
        }
    }

    /// <summary>
    /// The adventure layer: combat, monsters, weapons, levels, bounties and spells.
    /// </summary>
    public bool AdventureEnabled { get; set; } = true;

    /// <summary>
    /// Take monsters and arms that a saved world still has out of the rooms. What a player or an
    /// NPC carries stays.
    /// </summary>
    public void RemoveAdventureFromRooms()
    {
        if (Objects is null)
            return;

        var found = Objects.ListLoadedIds()
            .Where(id => Objects.Get<IMudObject>(id) is IAdventureOnly
                && Containers.GetContainer(id) is { } holder && Objects.Get<IRoom>(holder) is not null)
            .ToList();

        foreach (var id in found)
        {
            Containers.Remove(id);
            Objects.Destruct(id, this);
        }
    }

    /// <summary>
    /// Process spawns for a room that implements ISpawner.
    /// Creates any missing spawns up to the defined limits.
    /// </summary>
    /// <param name="roomId">The room ID to process spawns for</param>
    /// <param name="clock">The clock to use</param>
    /// <returns>Number of NPCs spawned</returns>
    public async Task<int> ProcessSpawnsAsync(string roomId, IClock clock)
    {
        if (Objects is null)
            return 0;

        // Get the room and check if it implements ISpawner
        var roomObj = Objects.Get<IRoom>(roomId);
        if (roomObj is not ISpawner spawner)
            return 0;

        int spawned = 0;

        foreach (var (blueprintId, maxCount) in spawner.Spawns)
        {
            // Count current spawns of this type globally (items can be picked up, NPCs can wander)
            var currentCount = CountSpawnsGlobally(blueprintId);
            var toSpawn = maxCount - currentCount;

            for (int i = 0; i < toSpawn; i++)
            {
                try
                {
                    if (!AdventureEnabled && await Objects.IsAdventureOnlyAsync(blueprintId))
                        break;

                    // Clone the NPC
                    var npc = await Objects.CloneAsync<IMudObject>(blueprintId, this);

                    // Place in room
                    Containers.Add(roomId, npc.Id);
                    await DressAsync(npc.Id);
                    PresenceLines.Appeared(this, npc.Id);
                    spawned++;
                }
                catch (Exception ex)
                {
                    Log.For("World").LogError(ex, "Failed to spawn {BlueprintId} in {RoomId}", blueprintId, roomId);
                }
            }
        }

        return spawned;
    }

    /// <summary>
    /// Make the clothes of someone who has an <see cref="IHasOutfit"/> and put them on. Each is given once;
    /// the state of the one who wears them remembers which.
    /// </summary>
    public async Task DressAsync(string id)
    {
        if (Objects?.Get<IHasOutfit>(id) is not { } wearer || Objects.GetStateStore(id) is not { } state)
            return;

        var given = state.Get<string[]>("outfit_given") ?? [];
        foreach (var (blueprint, colour) in wearer.Outfit.Where(o => !given.Contains(o.Blueprint)))
        {
            try
            {
                var item = await Objects.CloneAsync<IEquippable>(blueprint, this);
                Objects.GetStateStore(item.Id)!.Set("colour", colour);
                Containers.Add(id, item.Id);
                if (Equipment.GetEquipped(id, item.Slot) is null)
                    Equipment.Equip(id, item.Slot, item.Id);
                given = [.. given, blueprint];
                state.Set("outfit_given", given);
            }
            catch (Exception ex)
            {
                Log.For("World").LogError(ex, "{Id} could not be given {Blueprint} to wear", id, blueprint);
            }
        }
    }

    /// <summary>Dress everyone who is in the world: those of a save from before they had an outfit.</summary>
    public async Task DressEveryoneAsync()
    {
        foreach (var id in Objects?.ListInstanceIds().ToList() ?? [])
            await DressAsync(id);
    }

    /// <summary>
    /// Count how many instances of a specific blueprint exist globally.
    /// This counts all clones regardless of where they are (room, inventory, etc.)
    /// </summary>
    private int CountSpawnsGlobally(string blueprintId)
    {
        if (Objects is null)
            return 0;
        return Objects.CountInstancesForBlueprint(blueprintId);
    }
}
