using JitRealm.Mud;
using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using JitRealm.Mud.Network;
using JitRealm.Mud.Persistence;
using Microsoft.Extensions.Configuration;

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

// Load configuration from appsettings.json + environment variables
var baseDir = AppContext.BaseDirectory;
var configPath = Path.Combine(baseDir, "appsettings.json");

var configuration = new ConfigurationBuilder()
    .SetBasePath(baseDir)
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
    .AddEnvironmentVariables("JITREALM_")
    .Build();

var settings = new DriverSettings();
configuration.Bind(settings);
using var loggerFactory = JitRealm.Mud.Diagnostics.Log.CreateFactory(configuration);
JitRealm.Mud.Diagnostics.Log.Use(loggerFactory);
JitRealm.Mud.Security.SafeInvoker.Policy = JitRealm.Mud.Security.SecurityPolicy.From(settings.Security);

// Parse command-line arguments (override settings)
var serverMode = args.Contains("--server") || args.Contains("-s");
var perfBenchMode = args.Contains("--perfbench");
var seedKbMode = args.Contains("--seed-kb");
var (autoPlayer, autoPassword) = CommandLineOptions.Apply(args, settings, Console.WriteLine);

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

var worldDir = Path.Combine(baseDir, settings.Paths.WorldDirectory);
var saveDir = Path.Combine(baseDir, settings.Paths.SaveDirectory);
var savePath = Path.Combine(saveDir, settings.Paths.SaveFileName);

var state = new WorldState
{
    Objects = new ObjectManager(
        worldDir,
        new SystemClock(),
        forceGcOnUnload: settings.Performance.ForceGcOnUnload,
        forceGcEveryNUnloads: settings.Performance.ForceGcEveryNUnloads)
};

// Set up LLM service if enabled
if (settings.Llm.Enabled)
{
    var llmService = new OllamaLlmService(settings.Llm);
    state.LlmService = llmService;
    state.PauseLlmWithoutPlayers = settings.Llm.PauseWithoutPlayers;
    Console.WriteLine($"LLM service enabled: {settings.Llm.Provider} ({settings.Llm.Model})");

    // Set up debug logging if enabled
    if (settings.Llm.DebugEnabled)
    {
        state.LlmDebugger = new LlmDebugLogger(settings.Llm);
        Console.WriteLine($"LLM debug logging enabled: {settings.Llm.DebugLogPath}");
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
        Console.WriteLine("[Memory] Persistent NPC memory/goals enabled (PostgreSQL).");
        if (state.LlmService?.IsEmbeddingEnabled == true)
        {
            Console.WriteLine($"[Memory] Embeddings enabled: {settings.Llm.EmbeddingModel} ({settings.Memory.EmbeddingDimensions} dims)");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Memory] Failed to initialize memory system: {ex.Message}");
        Console.WriteLine("[Memory] Continuing without persistent NPC memory/goals.");
        memorySystem = null;
        state.MemorySystem = null;
    }
}

// Set up ban manager
state.BanManager = new BanManager(saveDir);
Console.WriteLine("[BanManager] Player ban system initialized.");

// Set up persistence
var provider = new JsonPersistenceProvider(savePath);
var persistence = new WorldStatePersistence(provider);
state.Persistence = persistence;

// Load daemons (long-lived service objects like TIME_D, WEATHER_D)
var daemonCount = await state.LoadDaemonsAsync(worldDir);
if (daemonCount > 0)
{
    Console.WriteLine($"[Daemons] Loaded {daemonCount} daemon(s)");
}

// Auto-load world state if a save file exists
if (await persistence.ExistsAsync())
{
    try
    {
        var loaded = await persistence.LoadAsync(state);
        if (loaded)
        {
            Console.WriteLine("[Persistence] World state restored from save file.");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Persistence] Failed to load world state: {ex.Message}");
        Console.WriteLine("[Persistence] Starting with fresh world state.");
    }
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
    if (!File.Exists(seedFile))
    {
        seedFile = Path.Combine(Directory.GetCurrentDirectory(), "World", "data", "kb_seed.txt");
    }
    await KbSeeder.SeedFromFileAsync(seedFile, memorySystem.WorldKnowledge);

    if (memorySystem is not null)
    {
        await memorySystem.DisposeAsync();
    }
    return;
}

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

    await server.RunAsync(cts.Token);
}
else
{
    // Single-player console mode
    // CommandLoop now handles player creation as a world object
    var loop = new CommandLoop(state, persistence, settings, autoPlayer, autoPassword);
    await loop.RunAsync();
}

// Auto-save world state on shutdown
try
{
    await persistence.SaveAsync(state);
    Console.WriteLine("[Persistence] World state saved.");
}
catch (Exception ex)
{
    Console.WriteLine($"[Persistence] Failed to save world state: {ex.Message}");
}

// Shutdown daemons
state.ShutdownDaemons();

if (memorySystem is not null)
{
    await memorySystem.DisposeAsync();
}
