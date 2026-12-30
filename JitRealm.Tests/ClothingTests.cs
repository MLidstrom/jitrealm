using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.Commands;
using JitRealm.Mud.Commands.Equipment;
using JitRealm.Mud.Commands.Inventory;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Clothes are items, bought in the shop and seen on whoever wears them. All of it without the adventure layer.</summary>
public sealed class ClothingTests : IAsyncLifetime
{
    private const string Shop = "Rooms/shop.cs";
    private const string Storage = "Rooms/shop_storage.cs";
    private const string Hat = "Items/straw_hat.cs";
    private static readonly string[] Clothes =
        [Hat, "Items/shirt.cs", "Items/skirt.cs", "Items/trousers.cs", "Items/boots.cs", "Items/scarf.cs", "Items/belt.cs",
            "Items/apron.cs", "Items/cloak.cs", "Items/satchel.cs"];

    private TestWorld _world = null!;
    private string _alice = null!;
    private string _bob = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.State.AdventureEnabled = false;
        foreach (var file in Clothes.Concat(["std/player.cs", "data/looks.json"]))
            _world.CopyFromRepo(file);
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
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, _world.State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private string Look(string id) => _world.State.Looks.Of(_world.State.Objects!.Get<IMudObject>(id))!;

    private async Task<string> Do(ICommand command, string line)
    {
        _world.Output.Clear();
        _world.State.Messages.Drain();
        await _world.RunAsync(command, _alice, line);
        var heard = _world.State.Messages.Drain().ToList();
        string Of(string id) => string.Join("|", heard.Where(m => m.ToId == id).Select(m => m.Content));
        return $"{string.Join("|", _world.Output.Concat([Of(_alice)]))} / {Of(_bob)}";
    }

    [Fact]
    public async Task PutOnChangedAndTakenOff()
    {
        var plain = Look(_alice);
        await _world.SpawnAsync("Items/shirt.cs", _alice, ("colour", "red"));
        await _world.SpawnAsync("Items/shirt.cs", _alice, ("colour", "green"));
        await _world.SpawnAsync(Hat, _alice, ("colour", "straw/blue"));

        var said = await Do(new EquipCommand(), "wear red shirt");
        Assert.Contains("You put on a red shirt.", said);
        Assert.Contains("Alice puts on a red shirt.", said);
        Assert.Contains("top=shirt/red;", Look(_alice));
        await Do(new EquipCommand(), "wear green shirt");
        Assert.Contains("top=shirt/green;", Look(_alice));
        await Do(new EquipCommand(), "equip hat");
        Assert.EndsWith(";head=straw_hat/straw/blue", Look(_alice));
        Assert.Equal(plain, Look(_bob));

        Assert.Contains("take off a straw hat with a blue band", await Do(new UnequipCommand(), "remove hat"));
        await Do(new UnequipCommand(), "remove shirt");
        Assert.Equal(plain, Look(_alice));
    }

    [Fact]
    public async Task WhatIsWornIsNeverPartOfTheAppearance()
    {
        await _world.SpawnAsync("Items/shirt.cs", _alice, ("colour", "red"));
        await _world.SpawnAsync(Hat, _alice);
        await Do(new EquipCommand(), "wear shirt");
        await Do(new EquipCommand(), "wear hat");

        Assert.Contains("Your top shows when you take off the red shirt.", await Do(new AppearanceCommand(), "appearance top tunic plum linen"));
        Assert.DoesNotContain("take off", await Do(new AppearanceCommand(), "appearance hair braid"));
        Assert.Contains("top=shirt/red;", Look(_alice));

        await Do(new UnequipCommand(), "remove shirt");
        await Do(new UnequipCommand(), "remove hat");
        Assert.Contains("top=tunic/plum/linen;", Look(_alice));
        Assert.DoesNotContain("head=", Look(_alice));
    }

    [Fact]
    public async Task GivenAwayItIsSeenOnTheOneWhoPutsItOn()
    {
        var hat = await _world.SpawnAsync(Hat, _alice);
        await Do(new EquipCommand(), "wear hat");

        await Do(new GiveCommand(), "give hat to bob");
        Assert.DoesNotContain("head=", Look(_alice) + Look(_bob));

        await _world.RunAsync(new EquipCommand(), _bob, "wear hat");
        Assert.Contains("head=straw_hat", Look(_bob));
        Assert.Contains(hat, _world.State.Containers.GetContents(_bob));
    }

    [Fact]
    public async Task BoughtInTheShopAndSoldBackWhileWorn()
    {
        foreach (var file in new[] { Shop, Storage, "npcs/shopkeeper.cs", "Items/shop_sign.cs" })
            _world.CopyFromRepo(file);
        await _world.State.Objects!.LoadAsync<IRoom>(Shop, _world.State);
        await _world.State.Objects.LoadAsync<IRoom>(Storage, _world.State);
        await _world.State.ProcessSpawnsAsync(Storage, _world.State.Clock);
        await _world.State.ProcessSpawnsAsync(Shop, _world.State.Clock);
        _world.State.Containers.Move(_alice, Shop);
        await _world.SpawnCoinsAsync(_alice, CoinMaterial.Silver, 50);

        // Everything is in stock, in more than one colour, and the arms are not
        var stock = _world.State.Containers.GetContents(Storage).Select(id => _world.State.Objects.Get<IItem>(id)!).ToList();
        Assert.All(Clothes, c => Assert.Contains(stock, i => i.Id.StartsWith(c)));
        Assert.DoesNotContain(stock, i => i is IArmor or IWeapon);
        Assert.Equal(3, stock.Where(i => i.Id.StartsWith(Hat)).Select(i => i.ShortDescription).Distinct().Count());
        var sign = _world.State.Containers.GetContents(Shop).Select(id => _world.State.Objects.Get<IReadable>(id)).OfType<IReadable>().Single();
        Assert.Matches("2x a straw hat with a red band +7 SC, 50 CC each", sign.ReadableText);

        await ShopAsync("buy", "red hat");
        await Do(new EquipCommand(), "wear hat");
        Assert.EndsWith("head=straw_hat/straw/red", Look(_alice));

        await ShopAsync("sell", "hat");
        Assert.DoesNotContain("head=", Look(_alice));
        Assert.Empty(_world.State.Equipment.GetAllEquipped(_alice));
        Assert.Equal(8, _world.State.Containers.GetContents(Storage).Count(id => id.StartsWith(Hat)));

        Task ShopAsync(string command, string what) => new LocalCommandDispatcher(_world.State)
            .TryExecuteAsync(_alice, command, what.Split(' '), id => _world.State.CreateContext(id));
    }

    [Fact]
    public async Task StillOnAndOfTheSameColourAfterLoggingInAgain()
    {
        // The next ones made would be of other colours
        await _world.SpawnAsync(Hat, _alice, ("colour", "straw/green"));
        await _world.SpawnAsync("Items/boots.cs", _alice, ("colour", "grey"));
        await Do(new EquipCommand(), "wear hat");
        await Do(new EquipCommand(), "wear boots");
        var before = Look(_alice);

        var inventory = new PlayerInventory(_world.State);
        var account = new PlayerAccountData();
        inventory.Save(_alice, account);
        inventory.Remove(_alice);
        Assert.DoesNotContain("head=", Look(_alice));
        await inventory.RestoreAsync(_bob, JsonSerializer.Deserialize<PlayerAccountData>(JsonSerializer.Serialize(account))!);

        Assert.Contains("feet=boots/grey;head=straw_hat/straw/green", before);
        Assert.Equal(before, Look(_bob));
    }

    [Fact]
    public async Task ColourAndWearerSurviveAReloadOfTheCode()
    {
        await _world.SpawnAsync(Hat, _alice, ("colour", "straw/green"));
        await Do(new EquipCommand(), "wear hat");

        await _world.State.Objects!.ReloadBlueprintAsync(Hat, _world.State);

        Assert.EndsWith("head=straw_hat/straw/green", Look(_alice));
    }

    /// <summary>What is worn, what it is called and how it is drawn agree for each garment and each colour.</summary>
    [Fact]
    public async Task EveryGarmentIsInTheListAndHasItsIcon()
    {
        var keys = new Dictionary<EquipmentSlot, string>
        {
            [EquipmentSlot.Head] = "head",
            [EquipmentSlot.Neck] = "neck",
            [EquipmentSlot.Body] = "top",
            [EquipmentSlot.Waist] = "waist",
            [EquipmentSlot.Legs] = "bottom",
            [EquipmentSlot.Feet] = "feet",
            [EquipmentSlot.Front] = "front",
            [EquipmentSlot.Back] = "back"
        };
        // The last two are worn in the village and not sold
        string[] own = ["Items/key_belt.cs", "Items/eyeshade.cs"];
        foreach (var file in own)
            _world.CopyFromRepo(file);
        foreach (var file in Clothes.Concat(own))
            for (var i = 0; i < 4; i++)
            {
                var item = _world.State.Objects!.Get<IWornLook>(await _world.SpawnAsync(file, TestWorld.Hub))!;
                Assert.Equal(keys[item.Slot], _world.State.Looks.Catalog!.KeyOf(item.WornLook));
                Assert.False(item is IAdventureOnly);
                Assert.InRange(item.Value, 3, 8);
                Assert.Equal(1, item.Weight);
                Assert.True(File.Exists(Path.Combine(Repository.Root, "web", "static", "assets", "icons", ((IHasIcon)item).IconKey + ".png")), file);
                Assert.True(Grammar.HasArticle(item.ShortDescription), item.ShortDescription);
            }
    }

    [Theory]
    [InlineData("crown")]
    [InlineData("straw_hat/straw")]
    [InlineData("straw_hat/straw/red;skin=dark")]
    [InlineData("straw_hat/straw/red/red")]
    [InlineData("")]
    public async Task AGarmentThatIsNotInTheListIsNotDrawn(string look)
    {
        var plain = Look(_alice);
        _world.Write("Items/odd.cs", $$"""
            using JitRealm.Mud;
            using JitRealm.World.Std;
            public sealed class Odd : ItemBase, IWornLook
            {
                public EquipmentSlot Slot => EquipmentSlot.Head;
                public string WornLook => "{{look}}";
                public void OnEquip(string whoId, IMudContext ctx) { }
                public void OnUnequip(string whoId, IMudContext ctx) { }
            }
            """);
        var odd = await _world.SpawnAsync("Items/odd.cs", _alice);
        _world.State.Equipment.Equip(_alice, EquipmentSlot.Head, odd);

        Assert.Equal(plain, Look(_alice));
    }

    [Fact]
    public async Task TheTemplateMakesSomethingToWear()
    {
        _world.Write("Items/smock.cs", File.ReadAllText(Path.Combine(Repository.Root, "World", "templates", "clothing.template"))
            .Replace("{{CLASS_NAME}}", "Smock").Replace("{{NAME}}", "smock").Replace("{{DESCRIPTION}}", "A smock."));
        await _world.SpawnAsync("Items/smock.cs", _alice, ("colour", "blue"));

        Assert.Contains("You put on a blue smock.", await Do(new EquipCommand(), "wear smock"));
        Assert.Contains("top=shirt/blue;", Look(_alice));
    }
}
