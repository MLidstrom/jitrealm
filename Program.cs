using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Network;
using JitRealm.Mud.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

// Load .env file if present (check project root and bin directory)
var envPaths = new[]
{
    Path.Combine(Directory.GetCurrentDirectory(), ".env"),  // Project root (development)
    Path.Combine(AppContext.BaseDirectory, ".env")          // Bin directory (production)
};
foreach (var path in envPaths)
{
    if (File.Exists(path))
    {
        DotNetEnv.Env.Load(path);
        break;
    }
}

// A task nobody waited for must not fail without a trace
TaskScheduler.UnobservedTaskException += (_, e) =>
{
    Console.Error.WriteLine($"Unobserved task exception: {e.Exception}");
    e.SetObserved();
};

// Load configuration from appsettings.json + environment variables
var baseDir = AppContext.BaseDirectory;
var configPath = Path.Combine(baseDir, "appsettings.json");

var configuration = DriverConfiguration.Build(baseDir);

var settings = new DriverSettings();
configuration.Bind(settings);
using var loggerFactory = Log.CreateFactory(configuration, settings.ServerLog);
Log.Use(loggerFactory);
JitRealm.Mud.Security.SafeInvoker.Policy = JitRealm.Mud.Security.SecurityPolicy.From(settings.Security);

// Parse command-line arguments (override settings)
// The web server is part of the multi-player server, so --web starts that
var serverMode = args.Contains("--server") || args.Contains("-s") || args.Contains("--web");
var perfBenchMode = args.Contains("--perfbench");
var seedKbMode = args.Contains("--seed-kb");

// dotnet run -- --forget-player <player>: erase a player from the NPC histories and exit
var forgetPlayerAt = Array.IndexOf(args, "--forget-player");
var forgetPlayer = forgetPlayerAt >= 0 && forgetPlayerAt + 1 < args.Length ? args[forgetPlayerAt + 1] : null;
if (forgetPlayerAt >= 0 && (forgetPlayer is null || !NpcHistory.IsPlayerName(forgetPlayer)))
{
    Console.WriteLine("Usage: --forget-player <player> (stop the server first, or use the forgetplayer command)");
    return;
}
var backfillEmbeddingsMode = args.Contains("--backfill-embeddings");
var (autoPlayer, autoPassword) = CommandLineOptions.Apply(args, settings, Console.WriteLine);
var configurationErrors = settings.Validate().ToList();
if (serverMode && settings.PlaintextRemoteError() is { } plaintextError)
    configurationErrors.Add(plaintextError);
if (configurationErrors.Count > 0)
{
    foreach (var error in configurationErrors)
        Console.Error.WriteLine($"Configuration error: {error}");
    Environment.ExitCode = 1;
    return;
}

// dotnet run -- --set-password <player>: change a password and exit
var setPasswordAt = Array.IndexOf(args, "--set-password");
if (setPasswordAt >= 0)
{
    if (setPasswordAt + 1 >= args.Length)
    {
        Console.WriteLine("Usage: --set-password <player>");
        Environment.ExitCode = 1;
        return;
    }

    Environment.ExitCode = await JitRealm.Mud.Players.PasswordTool.RunAsync(args[setPasswordAt + 1], settings);
    return;
}

// dotnet run -- --set-email <player> <address>: give an account an address and exit
var setEmailAt = Array.IndexOf(args, "--set-email");
if (setEmailAt >= 0)
{
    if (setEmailAt + 2 >= args.Length)
    {
        Console.WriteLine("Usage: --set-email <player> <address>");
        Environment.ExitCode = 1;
        return;
    }

    Environment.ExitCode = await JitRealm.Mud.Players.PasswordTool.SetEmailAsync(args[setEmailAt + 1], args[setEmailAt + 2], settings);
    return;
}

var worldDir = DataPath.ResolveWorld(settings.Paths.WorldDirectory);
Log.For("World").LogInformation("World directory: {Directory}", worldDir);
var saveDir = DataPath.Resolve(settings.Paths.SaveDirectory);
var savePath = Path.Combine(saveDir, settings.Paths.SaveFileName);

var state = new WorldState
{
    Objects = new ObjectManager(
        worldDir,
        new SystemClock(),
        forceGcOnUnload: settings.Performance.ForceGcOnUnload,
        forceGcEveryNUnloads: settings.Performance.ForceGcEveryNUnloads),
    AdventureEnabled = settings.Game.AdventureLayer
};

// Set up LLM service if enabled
if (settings.Llm.Enabled)
{
    var llmService = new OllamaLlmService(settings.Llm);
    state.LlmService = llmService;
    state.PauseLlmWithoutPlayers = settings.Llm.PauseWithoutPlayers;
    state.LlmReplies.PerMinute = settings.Llm.RepliesPerPlayerPerMinute;
    Log.For("Llm").LogInformation("LLM service enabled: {Provider} ({Model})", settings.Llm.Provider, settings.Llm.Model);

    // Set up debug logging if enabled
    if (settings.Llm.DebugEnabled)
    {
        state.LlmDebugger = new LlmDebugLogger(settings.Llm);
        WorldLog.LlmDebug = state.LlmDebugger;
        Log.For("Llm").LogInformation("LLM debug logging enabled: {Path}", settings.Llm.DebugLogPath);
    }
}

// Set up persistent NPC memory/goals system (Postgres + optional pgvector)
NpcMemorySystem? memorySystem = null;
if (settings.Memory.Enabled)
{
    try
    {
        memorySystem = await NpcMemorySystem.CreateAsync(settings.Memory, state.LlmService);
        state.MemorySystem = memorySystem;
        Log.For("Memory").LogInformation("Persistent NPC memory/goals enabled (PostgreSQL).");
        if (memorySystem.IsSemanticSearchEnabled)
        {
            Log.For("Memory").LogInformation("Embeddings enabled: {Model} ({Dimensions} dims)", settings.Llm.EmbeddingModel, settings.Memory.EmbeddingDimensions);
        }
    }
    catch (Exception ex)
    {
        Log.For("Memory").LogError(ex, "Failed to initialize the memory system. Continuing without persistent NPC memory/goals.");
        memorySystem = null;
        state.MemorySystem = null;
    }
}

// Set up ban manager
state.BanManager = new BanManager(saveDir);
state.Reports = new JitRealm.Mud.Social.ReportLog(saveDir);
Log.For("Bans").LogInformation("Player ban system initialized.");

// Set up persistence
var provider = new JsonPersistenceProvider(savePath);
var persistence = new WorldStatePersistence(provider);
state.Persistence = persistence;

// Load daemons (long-lived service objects like TIME_D, WEATHER_D)
var daemonCount = await state.LoadDaemonsAsync(worldDir);
if (daemonCount > 0)
{
    Log.For("Daemons").LogInformation("Loaded {Count} daemon(s)", daemonCount);
}

// Auto-load world state if a save file exists
if (await persistence.ExistsAsync())
{
    try
    {
        var loaded = await persistence.LoadAsync(state);
        if (loaded)
        {
            Log.For("Persistence").LogInformation("World state restored from save file.");
        }
    }
    catch (Exception ex)
    {
        Log.For("Persistence").LogError(ex, "Failed to load world state. Starting with fresh world state.");
    }
}

await state.DressEveryoneAsync();
JitRealm.Mud.Social.Sitting.ForgetAll(state);

// Map the world: PATHING_D only knows rooms that are loaded
state.StartRoomId = settings.Paths.StartRoom;
var mappedRooms = await state.LoadReachableRoomsAsync(settings.Paths.StartRoom);
var roomMap = state.MapFor(settings.Paths.StartRoom);
Log.For("World").LogInformation("Mapped {Count} room(s) from {Start}, {Placed} placed on the grid", mappedRooms, settings.Paths.StartRoom, roomMap.Places.Count);
foreach (var conflict in roomMap.Conflicts)
{
    Log.For("World").LogWarning("Room map: {Conflict}", conflict);
}

if (perfBenchMode)
{
    // Run a deterministic driver benchmark and exit.
    // Example:
    //   dotnet run -- --perfbench --blueprint std/perf_dummy.cs --count 2000 --ticks 5000
    await PerfHarness.RunAsync(baseDir, settings, args);
    return;
}

if (seedKbMode)
{
    // Seed the world knowledge base from a seed file and exit.
    // Example:
    //   dotnet run -- --seed-kb
    if (memorySystem is null)
    {
        Console.WriteLine("Error: Memory system is not available. Cannot seed KB.");
        Console.WriteLine("Check that Postgres is configured in appsettings.json.");
        return;
    }

    // Try worldDir first (production), then current working directory (development)
    var seedFile = Path.Combine(worldDir, "data", "kb_seed.txt");
    await KbSeeder.SeedFromFileAsync(seedFile, memorySystem.WorldKnowledge);

    if (memorySystem is not null)
    {
        await memorySystem.DisposeAsync();
    }
    return;
}

if (forgetPlayer is not null)
{
    if (memorySystem is null)
    {
        Console.WriteLine("Error: Memory system is not available, so no histories are stored.");
        return;
    }

    var removed = await state.History.ErasePlayerAsync(forgetPlayer);
    var summaries = await state.Summaries.ErasePlayerAsync(forgetPlayer);
    Console.WriteLine($"Erased {removed} rows about {forgetPlayer} from the NPC histories and {summaries} summaries. Long-term memories are not touched.");
    await memorySystem.DisposeAsync();
    return;
}

if (backfillEmbeddingsMode)
{
    // Give memories and knowledge stored without an embedding one now, and exit.
    // Example:
    //   dotnet run -- --backfill-embeddings
    var running = memorySystem?.BackfillEmbeddingsAsync(Console.WriteLine);
    if (running is null)
    {
        Console.WriteLine("Error: embeddings are not available. Check Memory.Enabled, Memory.UsePgvector and Llm.EmbeddingModel in appsettings.json.");
    }
    else
    {
        var result = await running;
        Console.WriteLine($"Done. Memories: {result.MemoriesFilled} filled, {result.MemoriesFailed} failed. " +
                          $"Knowledge base: {result.KbFilled} filled, {result.KbFailed} failed.");
        if (result.MemoriesFailed + result.KbFailed > 0)
            Console.WriteLine("Rows that failed are left as they are; check that the embedding model is running and run it again.");
    }

    if (memorySystem is not null)
        await memorySystem.DisposeAsync();
    return;
}

memorySystem?.StartPurging();
await state.History.LoadAsync();
await state.Summaries.LoadAsync();
state.Summaries.IsPlayerAsync = new JitRealm.Mud.Players.PlayerAccountService(settings).PlayerExistsAsync;
state.Usage = new JitRealm.Mud.Diagnostics.UsageReport(state, settings, worldDir);

if (serverMode)
{
    // Multi-player server mode
    var server = new GameServer(state, persistence, settings);

    // Handle Ctrl+C gracefully with force-quit on second press
    using var cts = new CancellationTokenSource();
    var ctrlCCount = 0;

    Console.CancelKeyPress += (_, e) =>
    {
        ctrlCCount++;
        if (ctrlCCount == 1)
        {
            // First Ctrl+C: try graceful shutdown
            Console.WriteLine("\nShutting down... (press Ctrl+C again to force quit)");
            e.Cancel = true;
            server.Stop();
            cts.Cancel();
        }
        else
        {
            // Second Ctrl+C: force quit
            Console.WriteLine("\nForce quitting...");
            e.Cancel = false; // Allow default termination
        }
    };

    GameLoopContext.Run(() => server.RunAsync(cts.Token), settings.GameLoop.ForceLoopThread);
}
else
{
    // Single-player console mode
    // CommandLoop now handles player creation as a world object
    var loop = new CommandLoop(state, persistence, settings, autoPlayer, autoPassword);
    GameLoopContext.Run(() => loop.RunAsync(), settings.GameLoop.ForceLoopThread);
}

// Auto-save world state on shutdown
try
{
    await persistence.SaveAsync(state);
    Log.For("Persistence").LogInformation("World state saved.");
}
catch (Exception ex)
{
    Log.For("Persistence").LogError(ex, "Failed to save world state.");
}

// Shutdown daemons
state.ShutdownDaemons();

if (memorySystem is not null)
{
    await memorySystem.DisposeAsync();
}
