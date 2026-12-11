using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.Network;
using JitRealm.Mud.Persistence;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// A world is saved, and loaded into a fresh one as after a restart.
/// </summary>
public sealed class WorldPersistenceTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private string _saveFile = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _saveFile = Path.Combine(_world.Root, "save", "world.json");
        _world.Write("daemons/clock_d.cs", """
            using JitRealm.Mud;

            public sealed class ClockD : DaemonBase, ITimeDaemon
            {
                public override string DaemonId => "TIME_D";
                public override string Name => "clock";
                public override string Description => "A clock.";
                public int Hour => Ctx?.State.Get<int>("hour") ?? 0;
                public int Minute => 0;
                public string TimeString => $"{Hour}:00";
                public bool IsNight => false;
                public bool IsDay => true;
                public string PeriodDescription => "It is day.";
            }
            """);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private WorldStatePersistence Persistence() => new(new JsonPersistenceProvider(_saveFile));

    /// <summary>A world as the server has it just before it loads the save file.</summary>
    private async Task<WorldState> StartAgainAsync()
    {
        var state = new WorldState { Objects = new ObjectManager(_world.Root, new SystemClock()) };
        await state.LoadDaemonsAsync(_world.Root);
        return state;
    }

    [Fact]
    public async Task ItemsContainersAndEquipmentSurviveARestart()
    {
        var living = await _world.SpawnLivingAsync();
        var coins = await _world.SpawnCoinsAsync(living, CoinMaterial.Gold, 7);
        var sword = await _world.SpawnAsync("Items/iron_sword.cs", living);
        _world.State.Equipment.Equip(living, EquipmentSlot.MainHand, sword);
        await Persistence().SaveAsync(_world.State);

        var state = await StartAgainAsync();
        Assert.True(await Persistence().LoadAsync(state));

        Assert.Contains(living, state.Containers.GetContents(TestWorld.Hub));
        Assert.Equal([coins, sword], state.Containers.GetContents(living).Order());
        Assert.Equal(7, state.Objects!.Get<IStackable>(coins)!.Amount);
        Assert.Equal(sword, state.Equipment.GetEquipped(living, EquipmentSlot.MainHand));
    }

    [Fact]
    public async Task ANewObjectAfterARestartDoesNotTakeTheIdOfASavedOne()
    {
        var saved = await _world.SpawnLivingAsync();
        await Persistence().SaveAsync(_world.State);

        var state = await StartAgainAsync();
        await Persistence().LoadAsync(state);
        var added = await state.Objects!.CloneAsync<IMudObject>("npcs/dummy.cs", state);

        Assert.NotEqual(saved, added.Id);
    }

    [Fact]
    public async Task ADaemonAnswersWithTheLoadedStateAfterARestart()
    {
        await _world.State.LoadDaemonsAsync(_world.Root);
        _world.State.Objects!.GetStateStore("daemons/clock_d.cs")!.Set("hour", 17);
        await Persistence().SaveAsync(_world.State);

        var state = await StartAgainAsync();
        await Persistence().LoadAsync(state);

        Assert.Equal(17, state.Daemons.Get<ITimeDaemon>("TIME_D")!.Hour);
    }

    [Fact]
    public async Task ADaemonAddedSinceTheSaveIsStillThere()
    {
        await Persistence().SaveAsync(_world.State);

        var state = await StartAgainAsync();
        await Persistence().LoadAsync(state);

        var daemon = state.Daemons.Get<ITimeDaemon>("TIME_D");
        Assert.NotNull(daemon);
        Assert.Same(daemon, state.Objects!.Get<ITimeDaemon>("daemons/clock_d.cs"));
    }

    [Fact]
    public async Task ADamagedSaveFileLeavesTheWorldAsItWas()
    {
        var living = await _world.SpawnLivingAsync();
        _world.Write("save/world.json", "{ \"version\": 3, \"instan");

        await Assert.ThrowsAsync<JsonException>(() => Persistence().LoadAsync(_world.State));

        Assert.NotNull(_world.State.Objects!.Get<IMudObject>(living));
    }

    [Fact]
    public async Task ASaveFromAnOlderVersionIsLoaded()
    {
        _world.Write("save/world.json", """
            {
              "version": 2,
              "instances": [ { "instanceId": "Items/bread_loaf.cs#000007", "blueprintId": "Items/bread_loaf.cs", "createdAt": "2025-03-01T10:00:00Z" } ],
              "containers": { "contents": { "Rooms/hub.cs": [ "Items/bread_loaf.cs#000007" ] } }
            }
            """);

        Assert.True(await Persistence().LoadAsync(_world.State));

        Assert.Equal(["Items/bread_loaf.cs#000007"], _world.State.Containers.GetContents(TestWorld.Hub));
    }

    [Fact]
    public async Task ASaveFromANewerVersionIsRefused()
    {
        var living = await _world.SpawnLivingAsync();
        _world.Write("save/world.json", $"{{ \"version\": {WorldSaveData.CurrentVersion + 1} }}");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Persistence().LoadAsync(_world.State));

        Assert.NotNull(_world.State.Objects!.Get<IMudObject>(living));
    }

    [Theory]
    [InlineData("{ \"version\": 3, \"instan")]
    [InlineData("")]
    [InlineData("null")]
    public async Task ADamagedSaveFileIsStillThereAfterTheNextSave(string damaged)
    {
        _world.Write("save/world.json", damaged);
        var persistence = Persistence();

        await Assert.ThrowsAnyAsync<Exception>(() => persistence.LoadAsync(_world.State));
        await persistence.SaveAsync(_world.State);

        Assert.Equal(damaged, File.ReadAllText(Assert.Single(KeptCopies())));
    }

    [Fact]
    public async Task ASaveWithAnObjectThatCannotBeRestoredIsKept()
    {
        _world.Write("save/world.json", """
            {
              "version": 3,
              "instances": [
                { "instanceId": "Items/gone.cs#000001", "blueprintId": "Items/gone.cs", "createdAt": "2025-03-01T10:00:00Z" },
                { "instanceId": "Items/bread_loaf.cs#000007", "blueprintId": "Items/bread_loaf.cs", "createdAt": "2025-03-01T10:00:00Z" }
              ]
            }
            """);
        var persistence = Persistence();

        Assert.True(await persistence.LoadAsync(_world.State));
        await persistence.SaveAsync(_world.State);

        Assert.NotNull(_world.State.Objects!.Get<IMudObject>("Items/bread_loaf.cs#000007"));
        Assert.Contains("Items/gone.cs#000001", File.ReadAllText(Assert.Single(KeptCopies())));
    }

    [Fact]
    public async Task ASaveThatLoadsCompletelyLeavesNoCopy()
    {
        await _world.SpawnLivingAsync();
        await Persistence().SaveAsync(_world.State);
        var persistence = Persistence();

        await persistence.LoadAsync(await StartAgainAsync());
        await persistence.SaveAsync(_world.State);

        Assert.Empty(KeptCopies());
    }

    [Fact]
    public async Task WithoutACopyAnUnreadSaveFileIsNotOverwritten()
    {
        _world.Write("save/world.json", "damaged");
        var persistence = new WorldStatePersistence(new CannotCopy(new JsonPersistenceProvider(_saveFile)));

        await Assert.ThrowsAsync<JsonException>(() => persistence.LoadAsync(_world.State));
        await Assert.ThrowsAsync<IOException>(() => persistence.SaveAsync(_world.State));

        Assert.Equal("damaged", File.ReadAllText(_saveFile));
    }

    [Fact]
    public async Task ADaemonIsStillThereWhenLoadingFailsHalfway()
    {
        _world.Write("save/world.json", "{ \"version\": 3, \"instances\": [ null ] }");
        var state = await StartAgainAsync();

        await Assert.ThrowsAnyAsync<Exception>(() => Persistence().LoadAsync(state));

        Assert.NotNull(state.Daemons.Get<ITimeDaemon>("TIME_D"));
    }

    [Fact]
    public async Task APlayerWhoWasInWhenTheWorldWasSavedIsNotLeftBehind()
    {
        var (player, bread) = await SpawnPlayerWithBreadAsync();
        var sword = await _world.SpawnAsync("Items/iron_sword.cs", TestWorld.Hub);
        await Persistence().SaveAsync(_world.State);

        var state = await StartAgainAsync();
        await Persistence().LoadAsync(state);

        Assert.Null(state.Objects!.Get<IMudObject>(player));
        Assert.Null(state.Objects.Get<IMudObject>(bread));
        Assert.Equal([sword], state.Containers.GetContents(TestWorld.Hub));
    }

    [Fact]
    public async Task APlayerWhoIsConnectedSurvivesALoad()
    {
        var (player, bread) = await SpawnPlayerWithBreadAsync();
        _world.State.Sessions.Add(new ConsoleSession { PlayerId = player, PlayerName = "tester" });
        await Persistence().SaveAsync(_world.State);

        await Persistence().LoadAsync(_world.State);

        Assert.NotNull(_world.State.Objects!.Get<IPlayer>(player));
        Assert.Equal([bread], _world.State.Containers.GetContents(player));
    }

    private async Task<(string Player, string Bread)> SpawnPlayerWithBreadAsync()
    {
        var player = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        return (player, await _world.SpawnAsync("Items/bread_loaf.cs", player));
    }

    private string[] KeptCopies() => Directory.GetFiles(Path.GetDirectoryName(_saveFile)!, "*.kept");

    private sealed class CannotCopy(IPersistenceProvider inner) : IPersistenceProvider
    {
        public Task SaveAsync(WorldSaveData data) => inner.SaveAsync(data);
        public Task<WorldSaveData?> LoadAsync() => inner.LoadAsync();
        public Task<bool> ExistsAsync() => inner.ExistsAsync();
        public Task DeleteAsync() => inner.DeleteAsync();
        public string KeepCopy() => throw new IOException("The disk is full.");
    }
}
