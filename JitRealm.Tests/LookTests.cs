using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.Commands.Social;
using JitRealm.Mud.Network.Web;
using Xunit;

namespace JitRealm.Tests;

/// <summary>How people look in the graphical client: the list of parts, the line that is sent and the command that changes it.</summary>
public sealed class LookTests
{
    private const string Standard = "man_normal;skin=tan;face=1;hair=short/brown;beard=none;glasses=none;top=tunic/blue/linen;bottom=trousers/grey;feet=boots/leather";

    private static LookCatalog Catalog()
    {
        var (catalog, error) = LookCatalog.Load(Path.Combine(Repository.Root, "World", "data", "looks.json"));
        Assert.Null(error);
        return catalog!;
    }

    private static async Task<(TestWorld World, string Player)> PlayerAsync()
    {
        var world = await TestWorld.CreateAsync();
        world.CopyFromRepo("data/looks.json");
        var player = await world.SpawnAsync("std/player.cs", TestWorld.Hub);
        world.AddSession(player, "Eve");
        return (world, player);
    }

    private static string? Look(TestWorld world, string id) => world.State.Looks.Of(world.State.Objects!.Get<IMudObject>(id));

    /// <summary>The words of the server and the pictures of the client are two files, and have to say the same.</summary>
    [Fact]
    public void EveryPartOfTheListHasItsPicture()
    {
        var catalog = Catalog();
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Root, "web", "static", "assets", "figures", "figures.json")));
        var book = file.RootElement;
        IEnumerable<string> Names(JsonElement e) => e.EnumerateObject().Select(p => p.Name).Order();
        var parts = book.GetProperty("parts");
        IEnumerable<string> OfKind(params string[] kinds) =>
            parts.EnumerateObject().Where(p => kinds.Contains(p.Value.GetProperty("kind").GetString())).Select(p => p.Name).Order();

        Assert.Equal(Names(book.GetProperty("bodies")), catalog.Bodies.Keys.Order());
        Assert.Equal(Names(book.GetProperty("dyes").GetProperty("skin")), catalog.Skin.Keys.Order());
        Assert.Equal(Names(book.GetProperty("dyes").GetProperty("hair")), catalog.HairColours.Keys.Order());
        Assert.Equal(Names(book.GetProperty("dyes").GetProperty("cloth")), catalog.Colours.Keys.Order());
        Assert.Equal(OfKind("hair"), catalog.Hair.Keys.Where(k => k != "none").Order());
        Assert.Equal(OfKind("beard"), catalog.Beards.Keys.Where(k => k != "none").Order());
        Assert.Equal(OfKind("glasses"), catalog.Glasses.Keys.Where(k => k != "none").Order());
        Assert.Equal(OfKind("top", "bottom", "feet", "apron", "belt", "scarf", "cloak", "visor", "hat"), catalog.Clothes.Keys.Order());
        foreach (var sex in book.GetProperty("bodies").EnumerateObject().Select(b => b.Value.GetProperty("sex").GetString()))
            Assert.All(catalog.Faces.Keys, face => Assert.True(parts.TryGetProperty($"face_{sex}_{face}", out _), $"{sex} {face}"));

        foreach (var (name, garment) in catalog.Clothes)
        {
            var dyes = parts.GetProperty(name).GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("dye").GetString()).ToHashSet();
            Assert.True(garment.Colours == (dyes.Contains("trim") ? 2 : dyes.Contains("main") ? 1 : 0), name);
        }
    }

    [Fact]
    public void TheLongestLineIsWithinItsLimit()
    {
        var catalog = Catalog();
        int Longest(IEnumerable<string> names) => names.Max(n => n.Length);
        var person = LookCatalog.Keys.Sum(key => 2 + key.Length + catalog.Choices(key).Max(choice =>
        {
            var (names, count) = catalog.ColoursOf(key, choice);
            return choice.Length + (count == 0 ? 0 : count * (1 + Longest(names)));
        }));
        // And one item in every other place
        var worn = catalog.Clothes.Where(c => !LookCatalog.Keys.Contains(c.Value.Slot)).GroupBy(c => c.Value.Slot)
            .Sum(slot => 2 + slot.Key.Length + slot.Max(c => c.Key.Length + c.Value.Colours * (1 + Longest(catalog.Colours.Keys))));

        // The body stands first, without its key and a semicolon before it
        Assert.InRange(person + worn - "body=;".Length, 1, LookCatalog.MaxLine);
    }

    [Theory]
    [InlineData(null, Standard)]
    [InlineData("", Standard)]
    [InlineData("woman_normal;hair=braid/auburn", "woman_normal;skin=tan;face=1;hair=braid/auburn;beard=none;glasses=none;top=tunic/blue/linen;bottom=trousers/grey;feet=boots/leather")]
    // Unknown values, a colour too few, headgear, the body twice and things that are no part of a line at all
    [InlineData("giant;skin=green;top=tunic/red;head=straw_hat/straw/red;hair=braid/auburn/red;=;x=y;feet", Standard)]
    [InlineData("skin=dark;man_normal", "man_normal;skin=dark;face=1;hair=short/brown;beard=none;glasses=none;top=tunic/blue/linen;bottom=trousers/grey;feet=boots/leather")]
    public void WhatIsNotInTheListIsAsInTheDefault(string? line, string expected)
    {
        var catalog = Catalog();
        var standard = Appearance.Read(catalog.Default, null, catalog).Person;

        Assert.Equal(expected, Appearance.Write(Appearance.Read(line, standard, catalog).Person));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "default": "man" }""")]
    public void ADamagedListGivesAnErrorAndNoList(string json)
    {
        var (catalog, error) = LookCatalog.Parse(json);

        Assert.Null(catalog);
        Assert.Contains("looks.json", error);
    }

    [Theory]
    [InlineData("\"braid\":", "\"Braid;x\":")]
    [InlineData("\"default\": \"man_normal", "\"default\": \"giant")]
    [InlineData("\"slot\": \"top\", \"colours\": 1", "\"slot\": \"top\", \"colours\": 3")]
    public void AListWithAFaultInItIsRefused(string from, string to) =>
        Assert.Null(LookCatalog.Parse(File.ReadAllText(Path.Combine(Repository.Root, "World", "data", "looks.json")).Replace(from, to)).Catalog);

    [Theory]
    [InlineData("npcs/villager_tom.cs")]
    [InlineData("npcs/lily.cs")]
    [InlineData("npcs/blacksmith.cs")]
    [InlineData("npcs/innkeeper.cs")]
    [InlineData("npcs/shopkeeper.cs")]
    [InlineData("npcs/postmaster.cs")]
    [InlineData("npcs/hollow_keeper.cs")]
    public async Task ThePeopleOfTheVillageAreMadeOfKnownParts(string blueprint)
    {
        using var world = await TestWorld.CreateAsync();
        world.CopyFromRepo("data/looks.json");
        world.CopyFromRepo(blueprint);
        var id = await world.SpawnAsync(blueprint, TestWorld.Hub);

        var (person, faults) = Appearance.Read(world.State.Objects!.Get<IHasAppearance>(id)!.Appearance, null, Catalog());

        Assert.Empty(faults);
        // The beard may be left out; the rest is said, so that a new default does not change anyone
        Assert.Equal(LookCatalog.Keys.Where(k => k is not ("beard" or "glasses")), LookCatalog.Keys.Where(k => k is not ("beard" or "glasses") && person.ContainsKey(k)));
        Assert.StartsWith(person["body"], Look(world, id));
    }

    [Fact]
    public async Task APlayerChangesOneThingAtATime()
    {
        var (world, player) = await PlayerAsync();
        using var _ = world;
        Assert.Equal(Standard, Look(world, player));

        async Task<string> Say(string line)
        {
            world.Output.Clear();
            await world.RunAsync(new AppearanceCommand(), player, line);
            return string.Join("\n", world.Output);
        }

        Assert.Contains("body is now: woman normal", await Say("appearance body woman normal"));
        await Say("appearance hair braid AUBURN");
        await Say("appearance beard full-beard");
        // A colour that is not given stays
        await Say("appearance top shirt");
        await Say("appearance hair loose");
        Assert.Equal("woman_normal;skin=tan;face=1;hair=loose/auburn;beard=full_beard;glasses=none;top=shirt/blue;bottom=trousers/grey;feet=boots/leather", Look(world, player));
        // One that is new follows the first
        await Say("appearance top tunic red");
        Assert.Contains("top=tunic/red/red", Look(world, player));

        var before = Look(world, player);
        Assert.Contains("things to wear", await Say("appearance head straw_hat"));
        Assert.Contains("To choose from: none, cropped, short, curly", await Say("appearance hair straw_hat"));
        Assert.Contains("Colours: green", await Say("appearance top shirt red;head=straw_hat"));
        Assert.Contains("Colours:", await Say("appearance top shirt red blue"));
        Assert.Contains("man normal, man slim, man stout, woman normal", await Say("appearance body"));
        Assert.Contains("loose, auburn", await Say("appearance"));
        Assert.Equal(before, Look(world, player));
    }

    [Fact]
    public async Task ALookSurvivesAReloadOfTheCode()
    {
        var (world, player) = await PlayerAsync();
        using var _ = world;
        await world.RunAsync(new AppearanceCommand(), player, "appearance hair braid red");
        await world.RunAsync(new AppearanceCommand(), player, "appearance hair braid black");
        var before = Look(world, player);
        Assert.Contains("braid/black", before);

        await world.State.Objects!.ReloadBlueprintAsync("std/player.cs", world.State);

        Assert.Equal(before, Look(world, player));
    }

    [Fact]
    public async Task ANewLookIsSentAsAChangeAndOnlyPeopleHaveOne()
    {
        var (world, player) = await PlayerAsync();
        using var _ = world;
        world.CopyFromRepo("data/tiles.json");
        world.Write("Rooms/cell.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Cell : IndoorRoomBase, IHasFloorPlan
            {
                protected override string GetDefaultName() => "Cell";
                protected override string GetDefaultDescription() => "Bare.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
                public IReadOnlyList<string> FloorPlan => new[] { "...", ".@.", "..." };
                public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string> { ['.'] = "floor_stone" };
                public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string>();
                public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string> { ['@'] = "start" };
            }
            """);
        await world.State.Objects!.LoadAsync<IRoom>("Rooms/cell.cs", world.State);
        world.State.Containers.Move(player, "Rooms/cell.cs");
        var dummy = await world.SpawnLivingAsync("Rooms/cell.cs");
        var before = SceneBuilder.Capture(world.State, player)!;
        Assert.Null(before.Entities.Single(e => e.Id == dummy).Look);
        Assert.Null(SceneBuilder.Diff(before, SceneBuilder.Capture(world.State, player)!));

        await world.RunAsync(new AppearanceCommand(), player, "appearance bottom skirt red");
        var update = SceneBuilder.Diff(before, SceneBuilder.Capture(world.State, player)!)!;

        Assert.Contains("bottom=skirt/red", Assert.Single(update.Changed!).Look);
    }

    [Fact]
    public async Task WithoutTheListNobodyHasALook()
    {
        using var world = await TestWorld.CreateAsync();
        var player = await world.SpawnAsync("std/player.cs", TestWorld.Hub);

        Assert.Null(Look(world, player));
        await world.RunAsync(new AppearanceCommand(), player, "appearance");
        Assert.Equal("Your appearance cannot be changed.", Assert.Single(world.Output));
    }
}
