using JitRealm.Mud;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Formatting;
using JitRealm.Mud.Network;

namespace JitRealm.Tests;

/// <summary>
/// An isolated world in a temp directory. Real item blueprints are copied from World/,
/// while rooms and NPCs are minimal fixtures, so changes to game content do not break tests.
/// </summary>
internal sealed class TestWorld : IDisposable
{
    public const string Hub = "Rooms/hub.cs";
    public const string Other = "Rooms/other.cs";

    private readonly string _root = Directory.CreateTempSubdirectory("jitrealm-test-").FullName;

    public WorldState State { get; }
    public List<string> Output { get; } = new();

    private TestWorld(IClock? clock)
    {
        var repoWorld = Path.Combine(Repository.Root, "World");
        var stdFiles = Directory.GetFiles(Path.Combine(repoWorld, "std"), "*.cs")
            .Select(path => "std/" + Path.GetFileName(path));
        foreach (var file in stdFiles.Concat(["Items/coin.cs", "Items/bread_loaf.cs", "Items/iron_sword.cs"]))
        {
            Write(file, File.ReadAllText(Path.Combine(repoWorld, file)));
        }

        Write(Hub, """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Hub : IndoorRoomBase
            {
                protected override string GetDefaultName() => "The Test Hub";
                protected override string GetDefaultDescription() => "A hub.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                {
                    ["north"] = "Rooms/other.cs",
                    ["northeast"] = "Rooms/other.cs",
                    ["up"] = "Rooms/other.cs"
                };
            }
            """);

        Write(Other, """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Other : IndoorRoomBase
            {
                protected override string GetDefaultName() => "Entrance Hall";
                protected override string GetDefaultDescription() => "Another room.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
            }
            """);

        Write("npcs/dummy.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Dummy : LivingBase
            {
                public override string Name => "dummy";
                public override IReadOnlyList<string> Aliases => new[] { "bob" };
            }
            """);

        Write("npcs/bobby.cs", """
            using JitRealm.Mud;

            public sealed class Bobby : LivingBase
            {
                public override string Name => "bobby";
            }
            """);

        State = new WorldState(clock);
        State.Objects = new ObjectManager(_root, new SystemClock());
    }

    public string Root => _root;

    public void CopyFromRepo(string file) =>
        Write(file, File.ReadAllText(Path.Combine(Repository.Root, "World", file)));

    public static async Task<TestWorld> CreateAsync(IClock? clock = null)
    {
        var world = new TestWorld(clock);
        await world.State.Objects!.LoadAsync<IRoom>(Hub, world.State);
        return world;
    }

    /// <summary>Clone a blueprint into a container, optionally overriding state values.</summary>
    public async Task<string> SpawnAsync(string blueprint, string containerId, params (string Key, object Value)[] values)
    {
        var obj = await State.Objects!.CloneAsync<IMudObject>(blueprint, State);
        var store = State.Objects.GetStateStore(obj.Id)!;
        foreach (var (key, value) in values)
        {
            if (value is int number) store.Set(key, number);
            else store.Set(key, (string)value);
        }

        State.Containers.Add(containerId, obj.Id);
        return obj.Id;
    }

    public Task<string> SpawnCoinsAsync(string containerId, CoinMaterial material, int amount) =>
        SpawnAsync("Items/coin.cs", containerId, ("material", material.ToString()), ("amount", amount));

    public Task<string> SpawnLivingAsync(string roomId = Hub) => SpawnAsync("npcs/dummy.cs", roomId);

    /// <summary>Amount of the single stack of a blueprint in a container, 0 if there is none.</summary>
    public int AmountIn(string containerId, string blueprint) =>
        State.Containers.GetContents(containerId)
            .Where(id => StackHelper.GetBlueprintId(id) == blueprint)
            .Sum(id => State.Objects!.Get<IStackable>(id)!.Amount);

    /// <summary>Make a player known to the session registry, as a login does.</summary>
    public void AddSession(string playerId, string playerName, bool wizard = false) =>
        State.Sessions.Add(new FakeSession { PlayerId = playerId, PlayerName = playerName, IsWizard = wizard });

    public CommandContext CommandContextFor(string playerId, string input = "") => new()
    {
        State = State,
        PlayerId = playerId,
        Session = State.Sessions.GetByPlayerId(playerId) ?? new FakeSession { PlayerId = playerId, PlayerName = "Tester" },
        Output = Output.Add,
        CreateContext = id => State.CreateContext(id),
        RawInput = input
    };

    public Task RunAsync(ICommand command, string playerId, string input)
    {
        var context = CommandContextFor(playerId, input);

        var args = input.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToArray();
        return command.ExecuteAsync(context, args);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Write(string relativePath, string content)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private sealed class FakeSession : ISession
    {
        public string SessionId { get; } = Guid.NewGuid().ToString();
        public string? PlayerId { get; set; }
        public string? PlayerName { get; set; }
        public bool IsWizard { get; set; }
        public bool SupportsAnsi { get; set; }
        public IMudFormatter Formatter { get; } = new PlainTextFormatter();
        public ITerminalUI? TerminalUI => null;
        public bool SupportsSplitScreen => false;
        public (int Width, int Height) TerminalSize { get; set; } = (80, 24);
        public bool IsConnected => true;
        public bool HasPendingInput => false;
        public bool HideInput { get; set; }
        public Task WriteLineAsync(string text) => Task.CompletedTask;
        public Task WriteAsync(string text) => Task.CompletedTask;
        public Task<string?> ReadLineAsync(CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<char?> ReadCharAsync(CancellationToken cancellationToken = default) => Task.FromResult<char?>(null);
        public Task CloseAsync() => Task.CompletedTask;
    }
}
