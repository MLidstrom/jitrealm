using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>A room's commands are seen by the others only when they have done something.</summary>
public sealed class LocalCommandTextTests : IAsyncLifetime
{
    private const string Square = "Rooms/village_square.cs";

    private TestWorld _world = null!;
    private string _alice = null!;
    private string _bob = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        foreach (var file in new[] { "std/player.cs", Square, "Items/bucket.cs" })
            _world.CopyFromRepo(file);
        await _world.State.Objects!.LoadAsync<IRoom>(Square, _world.State);
        _alice = await PlayerAsync("Alice");
        _bob = await PlayerAsync("Bob");
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> PlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", Square);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, _world.State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private async Task<(string Alice, string Bob)> RunAsync(string command, string argument)
    {
        _world.State.Messages.Drain();
        await new LocalCommandDispatcher(_world.State)
            .TryExecuteAsync(_alice, command, [argument], id => _world.State.CreateContext(id));
        var messages = _world.State.Messages.Drain().ToList();
        return (Of(_alice), Of(_bob));

        string Of(string id) => string.Join("|", messages.Where(m => m.ToId == id).Select(m => m.Content));
    }

    [Fact]
    public async Task ABuyerReadsThePriceAndTheOthersDoNot()
    {
        const string shop = "Rooms/shop.cs";
        const string storage = "Rooms/shop_storage.cs";
        foreach (var file in new[] { shop, storage, "Items/rusty_sword.cs" })
            _world.CopyFromRepo(file);
        await _world.State.Objects!.LoadAsync<IRoom>(shop, _world.State);
        await _world.State.Objects!.LoadAsync<IRoom>(storage, _world.State);
        await _world.SpawnAsync("Items/rusty_sword.cs", storage);
        foreach (var id in new[] { _alice, _bob })
            _world.State.Containers.Move(id, shop);
        await _world.SpawnCoinsAsync(_alice, CoinMaterial.Gold, 5);
        _world.CopyFromRepo("npcs/shopkeeper.cs");
        await _world.SpawnAsync("npcs/shopkeeper.cs", shop);

        var (alice, bob) = await RunAsync("buy", "sword");
        Assert.StartsWith("You purchase a rusty sword for ", alice);
        Assert.Equal("Alice buys a rusty sword.|Barnaby says: Thanks for your purchase!", bob);

        (alice, bob) = await RunAsync("sell", "sword");
        Assert.StartsWith("You sell a rusty sword for ", alice);
        Assert.Equal("Alice sells a rusty sword.", bob.Split('|')[0]);
    }

    [Fact]
    public async Task AShopkeeperTakesNoteOfACustomerWhoBuys()
    {
        const string shop = "Rooms/shop.cs";
        const string storage = "Rooms/shop_storage.cs";
        foreach (var file in new[] { shop, storage, "Items/rusty_sword.cs", "npcs/shopkeeper.cs" })
            _world.CopyFromRepo(file);
        await _world.State.Objects!.LoadAsync<IRoom>(shop, _world.State);
        await _world.State.Objects!.LoadAsync<IRoom>(storage, _world.State);
        await _world.SpawnAsync("Items/rusty_sword.cs", storage);
        _world.State.Containers.Move(_alice, shop);
        await _world.SpawnCoinsAsync(_alice, CoinMaterial.Gold, 5);
        var keeper = await _world.SpawnAsync("npcs/shopkeeper.cs", shop);
        var npc = _world.State.Objects!.Get<IMudObject>(keeper)!;
        System.Reflection.FieldInfo Field() { for (var t = npc.GetType(); t is not null; t = t.BaseType) if (t.GetField("_lastAttentionAt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) is { } f) return f; throw new InvalidOperationException(); }
        Assert.Equal(DateTime.MinValue, (DateTime)Field().GetValue(npc)!);

        await RunAsync("buy", "sword");

        Assert.True((DateTime.UtcNow - (DateTime)Field().GetValue(npc)!).TotalSeconds < 30);
    }

    [Fact]
    public async Task ThePostmasterTakesNoteOfWhoDoesTheirPostAndNobodyElseSeesAnything()
    {
        const string office = "Rooms/post_office.cs";
        foreach (var file in new[] { office, "npcs/postmaster.cs" })
            _world.CopyFromRepo(file);
        await _world.State.Objects!.LoadAsync<IRoom>(office, _world.State);
        foreach (var id in new[] { _alice, _bob })
            _world.State.Containers.Move(id, office);
        var postmaster = await _world.SpawnAsync("npcs/postmaster.cs", office);
        var npc = _world.State.Objects!.Get<IMudObject>(postmaster)!;
        System.Reflection.FieldInfo Field() { for (var t = npc.GetType(); t is not null; t = t.BaseType) if (t.GetField("_lastAttentionAt", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) is { } f) return f; throw new InvalidOperationException(); }
        Assert.Equal(DateTime.MinValue, (DateTime)Field().GetValue(npc)!);

        var (alice, bob) = await RunAsync("mail", "");

        Assert.True((DateTime.UtcNow - (DateTime)Field().GetValue(npc)!).TotalSeconds < 30);
        Assert.Equal("", bob);
        Assert.DoesNotContain("postmaster", alice, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ARoomsOwnSoundsHaveNoSpeaker()
    {
        _world.State.Messages.Drain();
        var ctx = _world.State.CreateContext(Square);
        ctx.Say("The wind rustles.");
        ctx.Emote("Something stirs.");

        Assert.Equal(
            new[] { "The wind rustles.", "Something stirs." },
            _world.State.Messages.Drain().Where(m => m.ToId == _bob).Select(m => m.Content));
    }

    [Fact]
    public async Task DrawingWaterIsSeenOnlyWhenThereIsSomethingToDrawItIn()
    {
        var (alice, bob) = await RunAsync("draw", "water");
        Assert.Equal("You need to be holding a bucket to draw water from the well.", alice);
        Assert.Equal("", bob);

        await _world.SpawnAsync("Items/bucket.cs", _alice);
        (alice, bob) = await RunAsync("draw", "water");
        Assert.Equal("You lower the bucket into the well and draw up cool, clear water.", alice);
        Assert.Equal("Alice draws water from the well.", bob);
    }
}
