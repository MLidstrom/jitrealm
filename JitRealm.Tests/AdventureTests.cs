using JitRealm.Mud;
using JitRealm.Mud.Commands.Combat;
using JitRealm.Mud.Diagnostics;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The game's own monsters, bounties, spells, weapons and rumours.
/// </summary>
public sealed class AdventureTests : IAsyncLifetime
{
    private const string Square = "Rooms/village_square.cs";

    private TestWorld _world = null!;
    private WorldState State => _world.State;
    private readonly ManualClock _clock = new(DateTimeOffset.UtcNow);

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        foreach (var file in new[]
                 {
                     "std/player.cs", "npcs/goblin.cs", "npcs/wolf.cs", "Items/health_potion.cs", "Items/wolf_pelt.cs",
                     "Items/rusty_sword.cs", "daemons/rumour_d.cs", "Rooms/village_square.cs", "Rooms/limbo.cs"
                 })
        {
            _world.CopyFromRepo(file);
        }

        Assert.True(await State.LoadDaemonAsync("daemons/rumour_d.cs"));
        await State.Objects!.LoadAsync<IRoom>(Square, State);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task AnAggressiveMonsterAttacksAfterItsDelay()
    {
        var player = await SpawnPlayerAsync();
        var wolf = await _world.SpawnAsync("npcs/wolf.cs", TestWorld.Hub);

        Beat(wolf);
        Assert.Null(State.Combat.GetCombatTarget(wolf));

        _clock.Advance(TimeSpan.FromSeconds(5));
        Beat(wolf);

        Assert.Equal(player, State.Combat.GetCombatTarget(wolf));
        Assert.Equal(wolf, State.Combat.GetCombatTarget(player));
        Assert.Contains("The wolf attacks you!", Notices(player));
    }

    [Fact]
    public async Task KillFindsAMonsterByAliasWhileBeingAttacked()
    {
        var player = await SpawnPlayerAsync();
        var goblin = await _world.SpawnAsync("npcs/goblin.cs", TestWorld.Hub);
        State.Combat.StartCombat(goblin, player, _clock.Now);

        await _world.RunAsync(new KillCommand(), player, "kill skrix");

        Assert.Equal(goblin, State.Combat.GetCombatTarget(player));
    }

    [Fact]
    public async Task ASlainMonsterPaysExperienceDropsLootAndComesBackHome()
    {
        var player = await SpawnPlayerAsync();
        var goblin = await _world.SpawnAsync("npcs/goblin.cs", TestWorld.Hub);
        Beat(goblin); // remembers its home

        await SlayAsync(player, goblin);

        Assert.Equal(30, State.Objects!.Get<IPlayer>(player)!.Experience);
        Assert.Equal("Rooms/limbo.cs", State.Containers.GetContainer(goblin));
        Assert.True(State.CreateContext(player).GetCopperValue(TestWorld.Hub) >= 150);

        _clock.Advance(TimeSpan.FromSeconds(61));
        Beat(goblin);

        Assert.Equal(TestWorld.Hub, State.Containers.GetContainer(goblin));
        Assert.True(State.Objects.Get<ILiving>(goblin)!.IsAlive);
    }

    /// <summary>
    /// Loot and a bounty can both ask for the first coin pile at once, from async void code.
    /// </summary>
    [Fact]
    public async Task ClonesAskedForAtTheSameTimeGetDifferentIds()
    {
        var first = _world.State.Objects!.CloneAsync<ICoin>("Items/coin.cs", _world.State);
        var second = _world.State.Objects!.CloneAsync<ICoin>("Items/coin.cs", _world.State);
        var coins = await Task.WhenAll(first, second);

        Assert.NotEqual(coins[0].Id, coins[1].Id);
    }

    [Fact]
    public async Task MarensBountyIsTakenInHerHutAndPaidWhenTheGnawerIsDead()
    {
        const string Hut = "Rooms/keeper_hut.cs";
        foreach (var file in new[] { Hut, "npcs/hollow_gnawer.cs", "Items/gnawer_fang.cs" })
            _world.CopyFromRepo(file);
        await State.Objects!.LoadAsync<IRoom>(Hut, State);
        var player = await SpawnPlayerAsync();

        // Not at the board, and not elsewhere
        await SayAsync(player, "quest", "take", "gnawer");
        Assert.Contains(Notices(player), line => line.Contains("Maren"));
        Assert.False(StateOf(player).Has("quest_gnawer"));

        // And the board's bounties are not given in her hut
        State.Containers.Move(player, Hut);
        await SayAsync(player, "quest", "take", "goblin");
        Assert.Contains(Notices(player), line => line.Contains("notice board"));

        await SayAsync(player, "quest", "take", "gnawer");
        Assert.True(StateOf(player).Has("quest_gnawer"));
        var gnawer = await _world.SpawnAsync("npcs/hollow_gnawer.cs", Hut);
        await SlayAsync(player, gnawer);

        Assert.Equal(-1, StateOf(player).Get<int>("quest_gnawer"));
        Assert.Equal(60 + 120, State.Objects!.Get<IPlayer>(player)!.Experience);
        for (var i = 0; i < 200 && State.CreateContext(player).GetCopperValue(player) < 600; i++)
            await Task.Delay(25);
        Assert.Equal(600, State.CreateContext(player).GetCopperValue(player));
    }

    [Fact]
    public async Task ABountyIsTakenAtTheBoardAndPaidWhenDone()
    {
        var player = await SpawnPlayerAsync();

        await SayAsync(player, "quest", "take", "goblin");
        Assert.Contains(Notices(player), line => line.Contains("notice board"));

        State.Containers.Move(player, Square);
        await SayAsync(player, "quest", "take", "goblin");
        var goblin = await _world.SpawnAsync("npcs/goblin.cs", Square);
        await SlayAsync(player, goblin);

        Assert.Equal(-1, StateOf(player).Get<int>("quest_goblin"));
        Assert.Equal(30 + 60, State.Objects!.Get<IPlayer>(player)!.Experience);
        // The purse is paid without holding up the fight
        for (var i = 0; i < 200 && State.CreateContext(player).GetCopperValue(player) < 300; i++)
            await Task.Delay(25);
        Assert.Equal(300, State.CreateContext(player).GetCopperValue(player));
    }

    [Fact]
    public async Task AWeaponEarnsANameAfterThreeOfAKind()
    {
        var player = await SpawnPlayerAsync();
        var sword = await _world.SpawnAsync("Items/rusty_sword.cs", player);
        State.Equipment.Equip(player, EquipmentSlot.MainHand, sword);

        for (var i = 0; i < 3; i++)
            await SlayAsync(player, await _world.SpawnAsync("npcs/wolf.cs", TestWorld.Hub));

        Assert.Equal("a rusty sword called Wolfbane", State.Objects!.Get<IItem>(sword)!.ShortDescription);
        Assert.Contains("3 wolf", State.Objects.Get<IMudObject>(sword)!.Description);
        Assert.Equal((4, 8), State.Objects.Get<IPlayer>(player)!.WeaponDamage);
    }

    [Fact]
    public async Task ARumourGrowsEachTimeItIsTold()
    {
        var player = await SpawnPlayerAsync();
        await SlayAsync(player, await _world.SpawnAsync("npcs/wolf.cs", TestWorld.Hub));
        dynamic rumours = State.Daemons.Get("RUMOUR_D")!;

        Assert.Equal("Tester killed a wolf.", (string)rumours.Tell());
        Assert.Contains("a whole pack of wolves", (string)rumours.Tell());
        Assert.Contains("a hundred wolves", (string)rumours.Tell());
    }

    [Fact]
    public async Task ASpellHurtsAFoeAndCostsFocus()
    {
        var player = await SpawnPlayerAsync();
        var wolf = await _world.SpawnAsync("npcs/wolf.cs", TestWorld.Hub);

        await SayAsync(player, "cast", "spark", "wolf");

        // Under a roof: three quarters of 8-12
        var hurt = 30 - State.Objects!.Get<ILiving>(wolf)!.HP;
        Assert.InRange(hurt, 6, 9);
        Assert.Equal(25 - 8, StateOf(player).Get<int>("focus"));
        Assert.Equal(wolf, State.Combat.GetCombatTarget(player));
    }

    [Fact]
    public async Task ADeadPlayerWakesInTheVillageSquare()
    {
        var player = await SpawnPlayerAsync();
        var wolf = await _world.SpawnAsync("npcs/wolf.cs", TestWorld.Hub);

        State.CreateContext(wolf, _clock).DealDamage(player, 999);
        Beat(player);
        Assert.Equal(TestWorld.Hub, State.Containers.GetContainer(player));

        _clock.Advance(TimeSpan.FromSeconds(6));
        Beat(player);

        Assert.Equal(Square, State.Containers.GetContainer(player));
        Assert.True(State.Objects!.Get<ILiving>(player)!.IsAlive);
    }

    [Theory]
    [InlineData("spark", true, false, false, true, true, 2.0)]
    [InlineData("spark", true, false, false, true, false, 1.5)]
    [InlineData("moonfire", true, false, true, false, false, 1.75)]
    [InlineData("moonfire", true, true, false, false, false, 0.6)]
    [InlineData("mend", true, true, false, false, false, 1.5)]
    [InlineData("spark", false, false, false, true, true, 0.75)]
    public void TheSkyDecidesHowStrongASpellIs(
        string spell, bool outdoors, bool day, bool night, bool rain, bool storm, double expected)
    {
        Assert.Equal(expected, SkyMagic.Strength(spell, outdoors, day, night, rain, storm));
    }

    private async Task<string> SpawnPlayerAsync()
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        State.Objects!.Get<IPlayer>(id)!.SetPlayerName("Tester", State.CreateContext(id));
        _world.AddSession(id, "Tester");
        return id;
    }

    private IStateStore StateOf(string id) => State.Objects!.GetStateStore(id)!;

    private void Beat(string id) => ((IHeartbeat)State.Objects!.Get<IMudObject>(id)!).Heartbeat(State.CreateContext(id, _clock));

    private Task SayAsync(string playerId, string command, params string[] args) =>
        ((IHasCommands)State.Objects!.Get<IMudObject>(playerId)!)
            .HandleLocalCommandAsync(command, args, playerId, State.CreateContext(playerId, _clock));

    /// <summary>Kill outright, then run what the monster does after the tick.</summary>
    private async Task SlayAsync(string playerId, string monsterId)
    {
        State.CreateContext(playerId, _clock).DealDamage(monsterId, 999);

        var monster = State.Objects!.Get<IMudObject>(monsterId)!;
        foreach (var callout in State.CallOuts.GetDueCallouts().Where(c => c.TargetId == monsterId))
            CallOutInvoker.TryInvoke(monster, callout, State.CreateContext(monsterId, _clock), Assert.Fail);

        // Dropping loot loads blueprints, so it may finish a moment later
        for (var i = 0; i < 200 && State.Containers.GetContainer(monsterId) != "Rooms/limbo.cs"; i++)
            await Task.Delay(25);
    }

    private List<string> Notices(string playerId)
    {
        var lines = State.Messages.Drain()
            .Where(m => m.Type == MessageType.Notice && m.ToId == playerId)
            .Select(m => m.Content)
            .ToList();
        return lines;
    }
}
