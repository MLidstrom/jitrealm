namespace JitRealm.Mud.Configuration;

/// <summary>
/// Configuration settings for the MUD driver.
/// Loaded from appsettings.json at startup.
/// </summary>
public sealed class DriverSettings
{
    /// <summary>A copy of what the console shows, in a file.</summary>
    public ServerLogSettings ServerLog { get; set; } = new();

    /// <summary>Why the telnet server may not be opened as configured, or null when it may.</summary>
    public string? PlaintextRemoteError()
    {
        if (!Server.TelnetEnabled || Server.AllowPlaintextRemote)
            return null;

        var address = Network.TelnetServer.ParseBindAddress(Server.BindAddress, _ => { });
        return System.Net.IPAddress.IsLoopback(address)
            ? null
            : $"Telnet is not encrypted, and Server.BindAddress '{Server.BindAddress}' lets other machines reach it. " +
              "Use SSH for them, or set Server.AllowPlaintextRemote=true to allow passwords in clear text.";
    }

    /// <summary>What is wrong with the configuration; empty when the server can start with it.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        void Port(string name, int value)
        {
            if (value is < 1 or > 65535)
                errors.Add($"{name} is {value}; a port is between 1 and 65535.");
        }

        void NotNegative(string name, int value)
        {
            if (value < 0)
                errors.Add($"{name} is {value}; it cannot be negative (0 turns the limit off).");
        }

        Port("Server.Port", Server.Port);
        Port("Ssh.Port", Ssh.Port);
        Port("Web.Port", Web.Port);
        NotNegative("Web.MaxConnections", Web.MaxConnections);
        NotNegative("Web.LoginTimeoutSeconds", Web.LoginTimeoutSeconds);
        if (Web.SessionHours < 1)
            errors.Add($"Web.SessionHours is {Web.SessionHours}; a login lasts at least an hour.");
        if (Web.RememberMeDays < 1)
            errors.Add($"Web.RememberMeDays is {Web.RememberMeDays}; it is at least one day.");
        foreach (var proxy in Web.TrustedProxies.Where(p => !System.Net.IPAddress.TryParse(p, out _)))
            errors.Add($"Web.TrustedProxies has \"{proxy}\", which is not an IP address.");
        NotNegative("Server.MaxConnections", Server.MaxConnections);
        NotNegative("Server.MaxConnectionsPerAddress", Server.MaxConnectionsPerAddress);
        NotNegative("Ssh.MaxConnectionsPerAddress", Ssh.MaxConnectionsPerAddress);
        NotNegative("Server.LoginTimeoutSeconds", Server.LoginTimeoutSeconds);
        NotNegative("Llm.MaxConcurrentRequests", Llm.MaxConcurrentRequests);
        NotNegative("Llm.MaxQueuedRequests", Llm.MaxQueuedRequests);
        NotNegative("Llm.RepliesPerPlayerPerMinute", Llm.RepliesPerPlayerPerMinute);
        NotNegative("ServerLog.MaxMegabytes", ServerLog.MaxMegabytes);
        NotNegative("Player.AutoAfkMinutes", Player.AutoAfkMinutes);
        NotNegative("Email.MaxPerAddressPerDay", Email.MaxPerAddressPerDay);
        NotNegative("Email.MaxPerSourcePerDay", Email.MaxPerSourcePerDay);
        NotNegative("Email.MaxPerDay", Email.MaxPerDay);
        if (Email.UsesSmtp)
            ValidateSmtp(errors, Port);
        else if (!Email.Delivery.Equals(EmailSettings.File, StringComparison.OrdinalIgnoreCase))
            errors.Add($"Email.Delivery is \"{Email.Delivery}\"; it is \"{EmailSettings.File}\" or \"{EmailSettings.Smtp}\".");
        return errors;
    }

    private void ValidateSmtp(List<string> errors, Action<string, int> port)
    {
        port("Email.Port", Email.Port);
        foreach (var (name, value) in new[] { ("Host", Email.Host), ("UserName", Email.UserName), ("Password", Email.Password) })
        {
            if (string.IsNullOrWhiteSpace(value))
                errors.Add($"Email.{name} is empty; sending mail needs it (environment variable JITREALM_Email__{name}).");
        }
        if (Mailing.EmailAddress.Normalize(Email.From) is null)
            errors.Add("Email.From is not an email address.");
        if (!Uri.TryCreate(Email.SiteUrl, UriKind.Absolute, out var site) || site.Scheme != Uri.UriSchemeHttps)
            errors.Add("Email.SiteUrl must be the https address where players reach the game; the links in the mail start with it.");
    }

    /// <summary>
    /// Whether a player can confirm an address: there is a web page for the link, and the mail arrives.
    /// Mail written to a file only reaches whoever sits at the server, so a server open to others is
    /// without mail until it has been set up. Players then keep logging in the way they did.
    /// </summary>
    public bool EmailAvailable =>
        Web.Enabled && (Email.UsesSmtp
            || !Web.BehindProxy && System.Net.IPAddress.IsLoopback(Network.TelnetServer.ParseBindAddress(Web.BindAddress, _ => { })));

    /// <summary>Where players reach the web client.</summary>
    public string SiteUrl => Email.SiteUrl.Length > 0 ? Email.SiteUrl.TrimEnd('/') : $"http://localhost:{Web.Port}";

    /// <summary>
    /// Server network settings.
    /// </summary>
    public ServerSettings Server { get; set; } = new();

    /// <summary>
    /// SSH server settings.
    /// </summary>
    public SshSettings Ssh { get; set; } = new();

    /// <summary>
    /// Web server settings.
    /// </summary>
    public WebSettings Web { get; set; } = new();

    /// <summary>
    /// The mail about accounts.
    /// </summary>
    public EmailSettings Email { get; set; } = new();

    /// <summary>
    /// Path configuration settings.
    /// </summary>
    public PathSettings Paths { get; set; } = new();

    /// <summary>
    /// Game loop timing settings.
    /// </summary>
    public GameLoopSettings GameLoop { get; set; } = new();

    /// <summary>
    /// Combat system settings.
    /// </summary>
    public CombatSettings Combat { get; set; } = new();

    /// <summary>
    /// Security and sandboxing settings.
    /// </summary>
    public SecuritySettings Security { get; set; } = new();

    /// <summary>
    /// Player default settings.
    /// </summary>
    public PlayerSettings Player { get; set; } = new();

    /// <summary>
    /// Performance and resource-usage tuning.
    /// </summary>
    public PerformanceSettings Performance { get; set; } = new();

    /// <summary>
    /// LLM (AI) settings for NPC conversations and behavior.
    /// </summary>
    public LlmSettings Llm { get; set; } = new();

    /// <summary>
    /// Display and formatting settings.
    /// </summary>
    public DisplaySettings Display { get; set; } = new();

    /// <summary>
    /// Persistent NPC memory/goals and shared world knowledge base settings.
    /// </summary>
    public MemorySettings Memory { get; set; } = new();

    /// <summary>
    /// Which parts of the game are on.
    /// </summary>
    public GameSettings Game { get; set; } = new();
}

/// <summary>
/// Which parts of the game are on. The social platform always is.
/// </summary>
public sealed class GameSettings
{
    /// <summary>
    /// Combat, monsters, weapons, levels, bounties and spells. False gives a peaceful game.
    /// </summary>
    public bool AdventureLayer { get; set; } = true;
}

/// <summary>
/// Performance tuning settings. Defaults are conservative for server mode.
/// </summary>
public sealed class ServerLogSettings
{
    /// <summary>Write the driver's log to a file as well as the console.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Where, relative to the working directory like <c>save/</c>.</summary>
    public string Path { get; set; } = "save/server.log";

    /// <summary>
    /// Above this size the file is renamed to .1, over the one before, and a new one is started
    /// (0 = no limit).
    /// </summary>
    public int MaxMegabytes { get; set; } = 20;
}

public sealed class PerformanceSettings
{
    /// <summary>
    /// If true, the driver may trigger full blocking GC cycles after unload/reload operations.
    /// This can help reclaim collectible AssemblyLoadContext memory, but it is CPU-expensive.
    /// </summary>
    public bool ForceGcOnUnload { get; set; } = false;

    /// <summary>
    /// If ForceGcOnUnload is enabled, run a forced GC only every N unload/reload operations.
    /// </summary>
    public int ForceGcEveryNUnloads { get; set; } = 25;

    /// <summary>How often a line about memory, disk and database use is written to save/usage.log (0 = never).</summary>
    public int UsageLogIntervalMinutes { get; set; } = 60;
}

/// <summary>
/// SSH server settings.
/// </summary>
public sealed class SshSettings
{
    /// <summary>
    /// Where the server keeps its SSH host key. Created on the first start. Keep it out of version
    /// control and readable by the server's account only.
    /// </summary>
    public string HostKeyPath { get; set; } = "hostkeys/ssh_host_ecdsa_key.pem";

    /// <summary>
    /// Whether to accept SSH connections. Off by default.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// TCP port for the SSH server.
    /// </summary>
    public int Port { get; set; } = 2222;

    /// <summary>
    /// Address the SSH server listens on. Same rules as <c>Server.BindAddress</c>: the default only
    /// accepts connections from this machine, "any" listens on all interfaces.
    /// </summary>
    public string BindAddress { get; set; } = "127.0.0.1";

    /// <summary>
    /// Maximum simultaneous SSH connections, logged in or not.
    /// </summary>
    public int MaxConnections { get; set; } = 50;

    /// <summary>
    /// Simultaneous SSH connections from one address (0 = unlimited). This machine itself is not counted.
    /// </summary>
    public int MaxConnectionsPerAddress { get; set; } = 10;

    /// <summary>
    /// Failed password attempts allowed on one connection before it is closed.
    /// </summary>
    public int MaxAuthAttempts { get; set; } = 3;

    /// <summary>
    /// Seconds a connection may take to log in before it is closed.
    /// </summary>
    public int LoginTimeoutSeconds { get; set; } = 60;
}

/// <summary>
/// Server network settings.
/// </summary>
public sealed class ServerSettings
{
    /// <summary>
    /// TCP port for the telnet server.
    /// </summary>
    public int Port { get; set; } = 4000;

    /// <summary>
    /// Whether the telnet server listens at all. Off: telnet is not encrypted, so passwords would be
    /// sent in clear text. Players use the web client or SSH.
    /// </summary>
    public bool TelnetEnabled { get; set; }

    /// <summary>
    /// Address the telnet server listens on. The default only accepts connections from this
    /// machine; use "any" (or 0.0.0.0) to listen on all interfaces. Telnet is not encrypted.
    /// </summary>
    public string BindAddress { get; set; } = "127.0.0.1";

    /// <summary>
    /// Allow telnet on an address other machines can reach. Off: the server does not start then,
    /// because passwords would cross the network in clear text.
    /// </summary>
    public bool AllowPlaintextRemote { get; set; }

    /// <summary>
    /// Maximum concurrent telnet connections (0 = unlimited). SSH has its own limit.
    /// </summary>
    public int MaxConnections { get; set; } = 100;

    /// <summary>
    /// Concurrent telnet connections from one address (0 = unlimited). This machine itself is not
    /// counted, so players behind a proxy on it do not share a limit.
    /// </summary>
    public int MaxConnectionsPerAddress { get; set; } = 10;

    /// <summary>
    /// Seconds a connection has to log in or create a player before it is closed (0 = no limit).
    /// </summary>
    public int LoginTimeoutSeconds { get; set; } = 120;

    /// <summary>
    /// Names no new player may take: the villagers' names and words that sound like staff.
    /// Names listed in the configuration are added to these.
    /// </summary>
    public List<string> ReservedNames { get; set; } =
    [
        "admin", "administrator", "wizard", "system", "server", "staff",
        "barnaby", "bertram", "cornelius", "greta", "lily", "tom", "skrix", "whiskers",
        "blacksmith", "innkeeper", "postmaster", "shopkeeper", "farmer", "villager"
    ];

    /// <summary>
    /// Welcome message shown to players on connect.
    /// Use {PlayerName} as placeholder.
    /// </summary>
    public string WelcomeMessage { get; set; } = "Welcome to JitRealm, {PlayerName}!";

    /// <summary>
    /// Name of the MUD displayed in startup messages.
    /// </summary>
    public string MudName { get; set; } = "JitRealm";

    /// <summary>
    /// Version string displayed in startup messages.
    /// </summary>
    public string Version { get; set; } = "0.29";
}

/// <summary>
/// Path configuration settings.
/// </summary>
public sealed class PathSettings
{
    /// <summary>
    /// Directory containing world object source files (relative to base directory).
    /// </summary>
    public string WorldDirectory { get; set; } = "World";

    /// <summary>
    /// Directory for save files (relative to the working directory, like players).
    /// </summary>
    public string SaveDirectory { get; set; } = "save";

    /// <summary>
    /// Name of the world save file.
    /// </summary>
    public string SaveFileName { get; set; } = "world.json";

    /// <summary>
    /// ID of the starting room for new players.
    /// </summary>
    public string StartRoom { get; set; } = "Rooms/start.cs";

    /// <summary>
    /// Blueprint ID for new player objects.
    /// </summary>
    public string PlayerBlueprint { get; set; } = "std/player.cs";

    /// <summary>
    /// Directory for player account files (relative to base directory).
    /// </summary>
    public string PlayersDirectory { get; set; } = "players";
}

/// <summary>
/// Game loop timing settings.
/// </summary>
public sealed class GameLoopSettings
{
    /// <summary>
    /// Delay in milliseconds between game loop iterations.
    /// Lower values = more responsive but higher CPU usage.
    /// </summary>
    public int LoopDelayMs { get; set; } = 50;

    /// <summary>
    /// Default heartbeat interval in seconds for objects with IHeartbeat.
    /// </summary>
    public int DefaultHeartbeatSeconds { get; set; } = 2;

    /// <summary>
    /// Save the world and the players who are in at regular intervals, so that a crash does not
    /// lose everything since the last shutdown.
    /// </summary>
    public bool AutoSaveEnabled { get; set; } = true;

    /// <summary>
    /// Auto-save interval in minutes (if enabled).
    /// </summary>
    public double AutoSaveIntervalMinutes { get; set; } = 5;

    /// <summary>
    /// Run the game loop and everything that continues from it on one thread, so that NPC code
    /// that waits for the LLM, the database or a command does not touch the world at the same
    /// time as the loop. Turn off only to find out whether a problem comes from it.
    /// </summary>
    public bool ForceLoopThread { get; set; } = true;
}

/// <summary>
/// Combat system settings.
/// </summary>
public sealed class CombatSettings
{
    /// <summary>
    /// Interval between combat rounds in seconds.
    /// </summary>
    public int RoundIntervalSeconds { get; set; } = 3;

    /// <summary>
    /// Base chance to successfully flee from combat (0-100).
    /// </summary>
    public int FleeChancePercent { get; set; } = 50;

    /// <summary>
    /// Base damage when fighting unarmed.
    /// </summary>
    public int UnarmedMinDamage { get; set; } = 1;

    /// <summary>
    /// Maximum unarmed damage.
    /// </summary>
    public int UnarmedMaxDamage { get; set; } = 3;
}

/// <summary>
/// Security and sandboxing settings.
/// </summary>
public sealed class SecuritySettings
{
    /// <summary>
    /// Timeout for hook invocations in milliseconds.
    /// Prevents infinite loops in world code.
    /// </summary>
    public int HookTimeoutMs { get; set; } = 5000;

    /// <summary>
    /// Timeout for callout method invocations in milliseconds.
    /// </summary>
    public int CallOutTimeoutMs { get; set; } = 10000;

    /// <summary>
    /// Timeout for heartbeat invocations in milliseconds.
    /// </summary>
    public int HeartbeatTimeoutMs { get; set; } = 5000;

    /// <summary>
    /// Enable verbose security logging.
    /// </summary>
    public bool VerboseLogging { get; set; } = false;
}

/// <summary>
/// Default player settings.
/// </summary>
public sealed class PlayerSettings
{
    /// <summary>
    /// New accounts that may be asked for from one network address per hour. Raise it only for tests
    /// that create many accounts.
    /// </summary>
    public int MaxRegistrationsPerHour { get; set; } = 3;

    /// <summary>
    /// Whether new players can be created. They are made in the web client only.
    /// </summary>
    public bool AllowRegistration { get; set; } = true;

    /// <summary>
    /// Starting HP for new players.
    /// </summary>
    public int StartingHP { get; set; } = 100;

    /// <summary>
    /// Maximum carry capacity in weight units.
    /// </summary>
    public int CarryCapacity { get; set; } = 100;

    /// <summary>
    /// Minutes without any input before a player is marked away automatically, as with <c>afk</c>.
    /// 0 turns it off. A player in a fight is never marked.
    /// </summary>
    public int AutoAfkMinutes { get; set; } = 10;

    /// <summary>
    /// HP regeneration per heartbeat.
    /// </summary>
    public int RegenPerHeartbeat { get; set; } = 1;

    /// <summary>
    /// XP multiplier for level progression.
    /// </summary>
    public double XpMultiplier { get; set; } = 1.5;

    /// <summary>
    /// Base XP required per level.
    /// </summary>
    public int BaseXpPerLevel { get; set; } = 100;

    /// <summary>
    /// [Obsolete] Starting gold for new players.
    /// Coins are now created as objects via CoinHelper. New players receive 10 GC + 50 SC.
    /// This property is retained for config file compatibility but is no longer used.
    /// </summary>
    [Obsolete("Coins are now objects. New players receive starting coins in PlayerInventory.RestoreAsync()")]
    public int StartingGold { get; set; } = 100;
}

/// <summary>
/// LLM settings for NPC AI.
/// </summary>
public sealed class LlmSettings
{
    /// <summary>
    /// Enable LLM-powered NPC behavior.
    /// </summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Make NPCs stop calling the LLM while nobody is logged in, so that they cannot
    /// run up costs on their own.
    /// </summary>
    public bool PauseWithoutPlayers { get; set; } = true;

    /// <summary>
    /// LLM provider for chat: "ollama" (default) or "openai", an OpenAI-compatible server
    /// such as Magnitude or llama.cpp (see <see cref="OpenAiUrl"/>). Embeddings always use Ollama.
    /// </summary>
    public string Provider { get; set; } = "ollama";

    /// <summary>
    /// API key sent to the Ollama server. Not needed for a local Ollama. When OllamaUrl is
    /// https://ollama.com and this is empty, the environment variable OLLAMA_API_KEY is used.
    /// </summary>
    public string ApiKey { get; set; } = "";

    /// <summary>
    /// Ollama server URL. Cloud models (names ending in "cloud") work through a local Ollama
    /// that is signed in, or directly against "https://ollama.com".
    /// </summary>
    public string OllamaUrl { get; set; } = "http://localhost:11434";

    /// <summary>
    /// Base URL of the OpenAI-compatible server used when Provider is "openai"; the driver adds
    /// "/chat/completions". For a local Magnitude: http://127.0.0.1:10100/inference/v1.
    /// </summary>
    public string OpenAiUrl { get; set; } = "http://127.0.0.1:10100/inference/v1";

    /// <summary>
    /// Bearer key for the OpenAI-compatible server. Empty sends none (a local server needs none).
    /// </summary>
    public string OpenAiApiKey { get; set; } = "";

    /// <summary>
    /// Model name to use (e.g., "llama3.2:7b", "mistral"). With Provider "openai" it is the
    /// model id the server lists.
    /// </summary>
    public string Model { get; set; } = "llama3.2:7b";

    /// <summary>
    /// Temperature for response generation (0.0-2.0).
    /// Lower = more deterministic, higher = more creative.
    /// </summary>
    public double Temperature { get; set; } = 0.8;

    /// <summary>
    /// Maximum tokens in response.
    /// </summary>
    public int MaxTokens { get; set; } = 150;

    /// <summary>
    /// How many NPC requests may be at the model at once; 0 means no limit. Story generation
    /// and embeddings are not counted.
    /// </summary>
    public int MaxConcurrentRequests { get; set; } = 3;

    /// <summary>
    /// How many NPC requests may wait for their turn. When more arrive the oldest is dropped.
    /// </summary>
    public int MaxQueuedRequests { get; set; } = 8;

    /// <summary>
    /// How many NPC replies one player can cause in a minute; 0 means no limit.
    /// </summary>
    public int RepliesPerPlayerPerMinute { get; set; } = 12;

    /// <summary>
    /// Timeout for LLM requests in milliseconds.
    /// </summary>
    public int TimeoutMs { get; set; } = 30000;

    /// <summary>
    /// Optional larger/slower model used for wizard/story generation (e.g. 29B creative prose model).
    /// If blank, falls back to <see cref="Model"/>.
    /// </summary>
    public string StoryModel { get; set; } = "";

    /// <summary>
    /// Reasoning for NPC replies: "false", "true" or a level such as "low". Empty uses the model's default.
    /// With Provider "openai", "false" becomes reasoning_effort "none" and a level is passed on as it is.
    /// Reasoning counts towards MaxTokens, so a model that thinks a lot can return an empty reply.
    /// </summary>
    public string Think { get; set; } = "";

    /// <summary>
    /// Reasoning for story generations, with the same values as <see cref="Think"/>.
    /// </summary>
    public string StoryThink { get; set; } = "";

    /// <summary>
    /// Temperature for story generations. Higher tends to be more creative.
    /// </summary>
    public double StoryTemperature { get; set; } = 0.9;

    /// <summary>
    /// Max tokens for story generations (often much higher than NPC replies).
    /// </summary>
    public int StoryMaxTokens { get; set; } = 900;

    /// <summary>
    /// Timeout for story generations in milliseconds.
    /// </summary>
    public int StoryTimeoutMs { get; set; } = 120000;

    /// <summary>
    /// Directory containing NPC prompt files (relative to World directory).
    /// </summary>
    public string PromptsDirectory { get; set; } = "npcs";

    /// <summary>
    /// Embedding model for semantic memory search (e.g., "nomic-embed-text", "mxbai-embed-large").
    /// If empty, semantic search is disabled and memory retrieval falls back to importance/recency.
    /// </summary>
    public string EmbeddingModel { get; set; } = "";

    /// <summary>
    /// Enable debug logging for LLM operations.
    /// </summary>
    public bool DebugEnabled { get; set; } = false;

    /// <summary>
    /// Path to the debug log file. Relative paths are relative to the working directory.
    /// </summary>
    public string DebugLogPath { get; set; } = "llm_debug.log";

    /// <summary>
    /// Log full prompts and responses (verbose mode). Otherwise just logs summaries.
    /// </summary>
    public bool DebugVerbose { get; set; } = false;

    /// <summary>
    /// When the debug log is bigger than this it is renamed to .1, over the one before it, and a new
    /// one is started (0 = no limit).
    /// </summary>
    public int DebugMaxMegabytes { get; set; } = 20;
}

/// <summary>
/// Display and formatting settings.
/// </summary>
public sealed class DisplaySettings
{
    /// <summary>
    /// Enable ANSI color codes by default for new sessions.
    /// </summary>
    public bool DefaultColorsEnabled { get; set; } = true;

    /// <summary>
    /// Enable split-screen terminal UI for telnet clients.
    /// When enabled, output appears in a scrolling region with fixed status bar and input line.
    /// </summary>
    public bool SplitScreenEnabled { get; set; } = true;

    /// <summary>
    /// Default terminal width assumption (used when client doesn't report size).
    /// </summary>
    public int DefaultTerminalWidth { get; set; } = 80;

    /// <summary>
    /// Default terminal height assumption (used when client doesn't report size).
    /// </summary>
    public int DefaultTerminalHeight { get; set; } = 24;

    /// <summary>
    /// Refresh status bar every N game loop ticks (0 = only on state changes).
    /// </summary>
    public int StatusBarRefreshTicks { get; set; } = 10;
}
