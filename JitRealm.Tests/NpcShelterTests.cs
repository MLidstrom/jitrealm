using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Wandering livings prefer to be indoors at night and in bad weather: they walk to a roof, stay
/// there while it lasts and wander again afterwards.
/// </summary>
public sealed class NpcShelterTests : IAsyncLifetime
{
    private TestWorld _world = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("daemons/pathing_d.cs");
        _world.CopyFromRepo("npcs/goblin.cs");

        Room("yard", "OutdoorRoomBase", "Yard", """["east"] = "Rooms/hut.cs", ["west"] = "Rooms/lane.cs" """);
        Room("lane", "OutdoorRoomBase", "Lane", """["east"] = "Rooms/yard.cs" """);
        Room("hut", "IndoorRoomBase", "Hut", """["west"] = "Rooms/yard.cs" """);

        _world.Write("daemons/time_t.cs", """
            using JitRealm.Mud;

            public sealed class TimeT : DaemonBase, ITimeDaemon
            {
                public override string DaemonId => "TIME_D";
                public int Hour => 12;
                public int Minute => 0;
                public string TimeString => "12:00";
                public bool IsNight => Ctx?.State.Get<bool>("night") ?? false;
                public bool IsDay => !IsNight;
                public string PeriodDescription => "";
            }
            """);
        _world.Write("daemons/weather_t.cs", """
            using JitRealm.Mud;

            public sealed class WeatherT : DaemonBase, IWeatherDaemon
            {
                public override string DaemonId => "WEATHER_D";
                public bool IsRaining => Ctx?.State.Get<bool>("rain") ?? false;
                public bool IsLowVisibility => false;
                public bool IsDangerous => false;
                public string WeatherDescription => "";
            }
            """);

        // Both walk at every heartbeat; the second knows the hut as one of its places
        _world.Write("npcs/walker.cs", """
            using JitRealm.Mud;

            public sealed class Walker : LivingBase
            {
                public override string Name => "walker";
                public override int WanderChance => 100;
                protected override int ShelterChance => 100;
            }
            """);
        _world.Write("npcs/homebody.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Homebody : LivingBase, IHasKeyLocations
            {
                public override string Name => "homebody";
                public override int WanderChance => 100;
                protected override int ShelterChance => 100;
                public IReadOnlyList<string> DefaultKeyLocations => new[] { "Hut" };
            }
            """);

        _world.State.StartRoomId = "Rooms/yard.cs";
        await _world.State.LoadReachableRoomsAsync("Rooms/yard.cs");
        await _world.State.LoadDaemonsAsync(_world.Root);
    }

    public Task DisposeAsync() { _world.Dispose(); return Task.CompletedTask; }

    private void Room(string id, string baseClass, string name, string exits) =>
        _world.Write($"Rooms/{id}.cs", $$"""
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class {{char.ToUpperInvariant(id[0]) + id[1..]}} : {{baseClass}}
            {
                protected override string GetDefaultName() => "{{name}}";
                protected override string GetDefaultDescription() => "{{name}}.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                {
                    {{exits}}
                };
            }
            """);

    private void Set(string daemon, string key, bool value) =>
        _world.State.Objects!.GetStateStore(_world.State.Daemons.Get<IDaemon>(daemon)!.Id)!.Set(key, value);

    private void Heartbeat(string npcId) =>
        ((IHeartbeat)_world.State.Objects!.Get<IMudObject>(npcId)!).Heartbeat(_world.State.CreateContext(npcId));

    private string? RoomOf(string npcId) => _world.State.Containers.GetContainer(npcId);

    private async Task<string> WalkerIn(string room, string blueprint = "npcs/walker.cs") =>
        await _world.SpawnAsync(blueprint, room);

    [Theory]
    [InlineData("WEATHER_D", "rain")]
    [InlineData("TIME_D", "night")]
    public async Task InRainOrAtNightAWalkerOutdoorsGoesUnderARoofAndStaysThere(string daemon, string key)
    {
        Set(daemon, key, true);
        var npc = await WalkerIn("Rooms/yard.cs");

        Heartbeat(npc);
        Assert.Equal("Rooms/hut.cs", RoomOf(npc));

        for (var i = 0; i < 30; i++) Heartbeat(npc);
        Assert.Equal("Rooms/hut.cs", RoomOf(npc));
    }

    [Fact]
    public async Task WhenItClearsTheWalkerWandersAgain()
    {
        Set("WEATHER_D", "rain", true);
        var npc = await WalkerIn("Rooms/hut.cs");
        for (var i = 0; i < 10; i++) Heartbeat(npc);
        Assert.Equal("Rooms/hut.cs", RoomOf(npc));

        Set("WEATHER_D", "rain", false);
        Heartbeat(npc);

        Assert.Equal("Rooms/yard.cs", RoomOf(npc));
    }

    [Fact]
    public async Task ALivingWithPlacesOfItsOwnWalksToTheNearestIndoorOneAcrossTheRooms()
    {
        Set("WEATHER_D", "rain", true);
        var npc = await WalkerIn("Rooms/lane.cs", "npcs/homebody.cs");

        Heartbeat(npc);
        Assert.Equal("Rooms/yard.cs", RoomOf(npc));
        Heartbeat(npc);
        Assert.Equal("Rooms/hut.cs", RoomOf(npc));
    }

    [Fact]
    public async Task InFineWeatherNothingChanges()
    {
        var npc = await WalkerIn("Rooms/hut.cs");

        Heartbeat(npc);

        // It wanders out as it always did
        Assert.Equal("Rooms/yard.cs", RoomOf(npc));
    }

    // The chores of a wanderer wait while it is dark or foul outside
    [Fact]
    public async Task AWanderersGoalPursuitWaitsInTheRain()
    {
        _world.State.LlmService = new OnLlm();
        var npc = await WalkerIn("Rooms/hut.cs");
        var live = _world.State.Objects!.Get<IMudObject>(npc)!;
        var think = live.GetType().GetMethod("ShouldThinkNow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        for (var t = live.GetType().BaseType; think is null && t is not null; t = t.BaseType)
            think = t.GetMethod("ShouldThinkNow", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        bool Thinks() => (bool)think!.Invoke(live, new object[] { _world.State.CreateContext(npc) })!;

        Assert.True(Thinks());

        Set("WEATHER_D", "rain", true);
        Assert.False(Thinks());

        Set("WEATHER_D", "rain", false);
        Assert.True(Thinks());
    }

    private sealed class OnLlm : ILlmService
    {
        public bool IsEnabled => true;
        public bool IsEmbeddingEnabled => false;
        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, LlmProfile profile, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<string?> CompleteWithHistoryAsync(string systemPrompt, IReadOnlyList<(string role, string content)> messages, LlmProfile profile, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult<float[]?>(null);
    }

    [Fact]
    public async Task WildMonstersStayOutInTheWeather()
    {
        var goblin = await _world.SpawnAsync("npcs/goblin.cs", "Rooms/yard.cs");
        var property = _world.State.Objects!.Get<IMudObject>(goblin)!.GetType()
            .GetProperty("SeeksShelter", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        Assert.False((bool)property.GetValue(_world.State.Objects.Get<IMudObject>(goblin))!);
    }
}
