using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network;
using JitRealm.Mud.Network.Web;
using JitRealm.Mud.Persistence;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

/// <summary>A real server with the web on a free port, used as a browser would.</summary>
public sealed class WebServerTests : IAsyncLifetime
{
    private const string Cellar = "Rooms/cellar.cs";
    private const string Password = "secret-pw";

    private readonly CancellationTokenSource _stop = new();
    private readonly DriverSettings _settings = new();
    private TestWorld _world = null!;
    private GameServer _server = null!;
    private Task _running = Task.CompletedTask;
    private string _origin = "";

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        Directory.CreateDirectory(Path.Combine(_world.Root, "Rooms"));
        File.WriteAllText(Path.Combine(_world.Root, "Rooms", "cellar.cs"), """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Cellar : IndoorRoomBase
            {
                protected override string GetDefaultName() => "The Cellar";
                protected override string GetDefaultDescription() => "Damp and dark.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                {
                    ["north"] = "Rooms/hub.cs",
                    ["trapdoor"] = "Rooms/other.cs"
                };
                public override IReadOnlySet<string> HiddenExits => new HashSet<string> { "trapdoor" };
            }
            """);

        _settings.Server.TelnetEnabled = false;
        _settings.Web.Enabled = true;
        _settings.Web.Port = 0;
        _settings.Web.StaticPath = Path.Combine(_world.Root, "site");
        _settings.Paths.PlayersDirectory = Path.Combine(_world.Root, "players");
        _settings.Paths.StartRoom = Cellar;
        _settings.GameLoop.LoopDelayMs = 10;

        var persistence = new WorldStatePersistence(new JsonPersistenceProvider(Path.Combine(_world.Root, "world.json")));
        _server = new GameServer(_world.State, persistence, _settings);
        _running = _server.RunAsync(_stop.Token);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (_server.WebPort == 0)
            await Task.Delay(10, timeout.Token);
        _origin = $"http://127.0.0.1:{_server.WebPort}";
    }

    public async Task DisposeAsync()
    {
        _stop.Cancel();
        await _running;
        _world.Dispose();
    }

    [Fact]
    public async Task ANewPlayerCanRegisterAndPlay()
    {
        using var browser = Browser();
        var response = await browser.PostAsync("/api/auth/register", "Tester");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var cookie = response.Headers.GetValues("Set-Cookie").Single();
        Assert.StartsWith("jitrealmsid=", cookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=lax", cookie);
        Assert.Equal("{\"authenticated\":true,\"name\":\"Tester\",\"isWizard\":false}",
            await browser.Http.GetStringAsync("/api/session"));

        using var socket = await browser.ConnectAsync();

        var auth = await socket.ExpectAsync("auth");
        Assert.Equal("Tester", auth.GetProperty("playerName").GetString());
        Assert.Equal(1, auth.GetProperty("protocol").GetInt32());

        var room = (await socket.ExpectAsync("state", m => m.GetProperty("state").TryGetProperty("room", out _)))
            .GetProperty("state");
        Assert.Equal("The Cellar", room.GetProperty("room").GetProperty("name").GetString());
        Assert.Equal(new[] { "north" }, room.GetProperty("room").GetProperty("exits").EnumerateArray()
            .Select(e => e.GetProperty("direction").GetString()));
        Assert.DoesNotContain("trapdoor", room.GetRawText());
        Assert.DoesNotContain("other", room.GetProperty("map").GetRawText());

        await socket.SendInputAsync("look");
        await socket.ExpectOutputAsync("Damp and dark.");

        await _world.SpawnAsync("Items/bread_loaf.cs", Cellar);
        await socket.SendInputAsync("get bread");
        var carrying = await socket.ExpectAsync("state", m => m.GetProperty("state").GetProperty("player")
            .GetProperty("inventory").EnumerateArray().Any(i => i.GetProperty("name").GetString()!.Contains("bread")));
        Assert.Equal("food", carrying.GetProperty("state").GetProperty("player").GetProperty("inventory")
            .EnumerateArray().Single(i => i.GetProperty("name").GetString()!.Contains("bread")).GetProperty("consume").GetString());
        Assert.Equal("food", carrying.GetProperty("state").GetProperty("player").GetProperty("inventory")
            .EnumerateArray().Single(i => i.GetProperty("name").GetString()!.Contains("bread")).GetProperty("icon").GetString());
        // A new player has no experience and has the first goal ahead
        Assert.True(carrying.GetProperty("state").GetProperty("player").GetProperty("xpNext").GetInt32() > 0);

        await socket.SendInputAsync("go north");
        var moved = await socket.ExpectAsync("state", m => m.GetRawText().Contains("The Test Hub"));
        Assert.Equal(2, moved.GetProperty("state").GetProperty("map").GetProperty("places").GetArrayLength());
        // One line between the two visited rooms, however many exits join them
        Assert.Equal(1, moved.GetProperty("state").GetProperty("map").GetProperty("links").GetArrayLength());
        Assert.Contains("coins", moved.GetProperty("state").GetProperty("player").EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task ABrowserSeesTheSceneWalksStepsAndGoesThroughADoor()
    {
        _world.Write("data/tiles.json", File.ReadAllText(Path.Combine(Repository.Root, "World", "data", "tiles.json")));
        _world.Write("Rooms/loft.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Loft : IndoorRoomBase, IHasFloorPlan
            {
                protected override string GetDefaultName() => "The Loft";
                protected override string GetDefaultDescription() => "Dusty.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                    { ["north"] = "Rooms/cellar.cs" };
                public override IReadOnlyDictionary<string, string> Details => new Dictionary<string, string> { ["chair"] = "A chair." };
                public IReadOnlyList<string> FloorPlan => new[] { "##N##", "#..C#", "#...#", "#.@.#", "#####" };
                public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
                    { ['#'] = "wall_wood", ['.'] = "floor_wood", ['C'] = "chair" };
                public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north" };
                public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string> { ['@'] = "start" };
            }
            """);
        _settings.Paths.StartRoom = "Rooms/loft.cs";

        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        using var socket = await browser.ConnectAsync();
        var auth = await socket.ExpectAsync("auth");
        Assert.Contains("scene", auth.GetProperty("features").EnumerateArray().Select(f => f.GetString()));

        // Told by an update, or by a whole scene when the world files above are read again meanwhile
        var view = new SceneView(socket);
        await view.UntilAsync(() => view.You is not null);
        var you = view.You!;
        Assert.Equal((2, 3), view.Places[you]);

        await socket.SendTextAsync("""{"type":"step","direction":"west"}""");
        await view.UntilAsync(() => view.Places[you] == (1, 3));

        await socket.SendTextAsync("""{"type":"walk","x":0,"y":0}""");
        Assert.Equal("walk_invalid", (await socket.ExpectAsync("error")).GetProperty("code").GetString());

        await socket.SendTextAsync("""{"type":"walk","x":2,"y":0,"exit":"south"}""");
        Assert.Equal("walk_invalid", (await socket.ExpectAsync("error")).GetProperty("code").GetString());

        // Two quarter turns to the left, from west
        await socket.SendTextAsync("""{"type":"turn","way":"left"}""");
        await socket.SendTextAsync("""{"type":"turn","way":"left"}""");
        await view.UntilAsync(() => view.Places[you] == (1, 3) && view.Facings[you] == 3);
        await socket.SendTextAsync("""{"type":"turn","way":"up"}""");
        Assert.Equal("invalid_message", (await socket.ExpectAsync("error")).GetProperty("code").GetString());

        // Whoever sits is asked for nothing: a click on the floor gets them up, and then they walk
        await socket.SendTextAsync("""{"type":"sit","x":3,"y":1}""");
        await view.UntilAsync(() => view.Places[you] == (3, 1));
        await socket.SendTextAsync("""{"type":"walk","x":0,"y":0}""");
        Assert.Equal("walk_invalid", (await socket.ExpectAsync("error")).GetProperty("code").GetString());
        await socket.SendTextAsync("""{"type":"walk","x":1,"y":3}""");
        await socket.ExpectOutputAsync("You stand up.");
        await view.UntilAsync(() => view.Places[you] == (1, 3));

        // A step towards the wall only turns one that way
        await socket.SendTextAsync("""{"type":"step","direction":"west"}""");
        await view.UntilAsync(() => view.Places[you] == (1, 3) && view.Facings[you] == 1);

        for (var i = 0; i < 20; i++)
            await socket.SendTextAsync("""{"type":"step","direction":"west"}""");
        await socket.ExpectAsync("error", m => m.GetProperty("code").GetString() == "walk_rate_limited");
        // The limit refills before the next walk
        await Task.Delay(1500);

        await socket.SendInputAsync("say hello");
        Assert.Equal("hello", (await socket.ExpectAsync("bubble")).GetProperty("text").GetString());

        // To the door, and out through it: the cellar has no plan
        await socket.SendTextAsync("""{"type":"walk","x":2,"y":0,"exit":"north"}""");
        await socket.ExpectOutputAsync("The Cellar");
        await socket.ExpectAsync("scene", m => m.GetProperty("scene").ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public async Task ABrowserIsAskedForALookUntilOneIsChosenOrSkipped()
    {
        const string chosen = "woman_normal;skin=dark;face=2;hair=braid/black;beard=none;glasses=none;top=shirt/plum;bottom=skirt/grey;feet=boots/brown";
        _world.CopyFromRepo("data/looks.json");
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");

        using (var socket = await browser.ConnectAsync())
        {
            var first = await socket.ExpectAsync("appearance");
            Assert.True(first.GetProperty("first").GetBoolean());
            Assert.StartsWith("man_normal;", first.GetProperty("look").GetString());
            var parts = first.GetProperty("parts").EnumerateArray().ToDictionary(p => p.GetProperty("key").GetString()!);
            Assert.Equal(LookCatalog.Keys, parts.Keys);
            Assert.Equal(2, parts["top"].GetProperty("options").EnumerateArray()
                .Single(o => o.GetProperty("name").GetString() == "tunic").GetProperty("colours").GetInt32());
            Assert.Contains("auburn", parts["hair"].GetProperty("colours").EnumerateArray().Select(c => c.GetString()));
        }

        // Nothing was answered, so the question comes again; no means no from then on
        using (var socket = await browser.ConnectAsync())
        {
            Assert.True((await socket.ExpectAsync("appearance")).GetProperty("first").GetBoolean());
            await socket.SendTextAsync("""{"type":"appearance","skip":true}""");
            await socket.SendTextAsync("""{"type":"appearance"}""");
            Assert.False((await socket.ExpectAsync("appearance")).GetProperty("first").GetBoolean());
        }

        using (var socket = await browser.ConnectAsync())
        {
            await socket.SendTextAsync("""{"type":"appearance"}""");
            Assert.False((await socket.ExpectAsync("appearance")).GetProperty("first").GetBoolean());

            // A hat, a part that is missing, one that does not exist, and too long a line
            foreach (var refused in new[] { chosen + ";head=straw_hat/straw/red", chosen.Replace(";face=2", ""), chosen.Replace("plum", "gold") })
            {
                await socket.SendTextAsync(JsonSerializer.Serialize(new { type = "appearance", look = refused }));
                Assert.Equal("appearance_refused", (await socket.ExpectAsync("error")).GetProperty("code").GetString());
            }
            await socket.SendTextAsync(JsonSerializer.Serialize(new { type = "appearance", look = new string('a', LookCatalog.MaxLine + 1) }));
            Assert.Equal("invalid_message", (await socket.ExpectAsync("error")).GetProperty("code").GetString());

            await socket.SendTextAsync(JsonSerializer.Serialize(new { type = "appearance", look = chosen }));
            await socket.ExpectOutputAsync("Your appearance is saved.");
            await socket.SendTextAsync("""{"type":"appearance"}""");
            Assert.Equal(chosen, (await socket.ExpectAsync("appearance")).GetProperty("look").GetString());
        }
    }

    [Fact]
    public async Task StepsLeadToADoorAndOutThroughIt()
    {
        _world.Write("data/tiles.json", File.ReadAllText(Path.Combine(Repository.Root, "World", "data", "tiles.json")));
        _world.Write("Rooms/loft.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Loft : IndoorRoomBase, IHasFloorPlan
            {
                protected override string GetDefaultName() => "The Loft";
                protected override string GetDefaultDescription() => "Dusty.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                    { ["north"] = "Rooms/cellar.cs", ["west"] = "Rooms/hub.cs" };
                public override IReadOnlySet<string> HiddenExits => new HashSet<string> { "west" };
                public IReadOnlyList<string> FloorPlan => new[] { "##N##", "#...#", "W.@.#", "#####" };
                public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
                    { ['#'] = "wall_wood", ['.'] = "floor_wood" };
                public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north", ['W'] = "west" };
                public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string> { ['@'] = "start" };
            }
            """);
        _settings.Paths.StartRoom = "Rooms/loft.cs";
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        using var socket = await browser.ConnectAsync();
        var view = new SceneView(socket);
        await view.UntilAsync(() => view.You is not null);
        var you = view.You!;

        // The secret door is a wall to whoever steps against it
        await StepAsync("west", (1, 2));
        await socket.SendTextAsync("""{"type":"step","direction":"west"}""");
        await StepAsync("east", (2, 2));

        await StepAsync("north", (2, 1));
        await StepAsync("north", (2, 0));
        Assert.DoesNotContain("The Cellar", view.Text);
        await socket.SendTextAsync("""{"type":"step","direction":"north"}""");
        await view.UntilAsync(() => view.Text.Contains("The Cellar"));

        async Task StepAsync(string way, (int, int) to)
        {
            await socket.SendTextAsync($$"""{"type":"step","direction":"{{way}}"}""");
            await view.UntilAsync(() => view.Places[you] == to);
        }
    }

    [Fact]
    public async Task TwoBrowsersInOneRoomAreToldTheSamePlaces()
    {
        _world.Write("data/tiles.json", File.ReadAllText(Path.Combine(Repository.Root, "World", "data", "tiles.json")));
        _world.Write("Rooms/loft.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Loft : IndoorRoomBase, IHasFloorPlan
            {
                protected override string GetDefaultName() => "The Loft";
                protected override string GetDefaultDescription() => "Dusty.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>
                    { ["north"] = "Rooms/cellar.cs" };
                public IReadOnlyList<string> FloorPlan => new[] { "##N##", "#...#", "#...#", "#.@.#", "#####" };
                public IReadOnlyDictionary<char, string> Legend => new Dictionary<char, string>
                    { ['#'] = "wall_wood", ['.'] = "floor_wood" };
                public IReadOnlyDictionary<char, string> Doors => new Dictionary<char, string> { ['N'] = "north" };
                public IReadOnlyDictionary<char, string> Spots => new Dictionary<char, string> { ['@'] = "start" };
            }
            """);
        _settings.Paths.StartRoom = "Rooms/loft.cs";

        using var first = Browser();
        await first.PostAsync("/api/auth/register", "Alpha");
        using var second = Browser();
        await second.PostAsync("/api/auth/register", "Bravo");

        using var alpha = await first.ConnectAsync();
        var one = new SceneView(alpha);
        await one.UntilAsync(() => one.You is not null);

        using var bravo = await second.ConnectAsync();
        var two = new SceneView(bravo);
        await two.UntilAsync(() => two.You is not null);
        var (alphaId, bravoId) = (one.You!, two.You!);

        // Both are told of both, at the same places
        await one.UntilAsync(() => one.Places.ContainsKey(bravoId));
        await two.UntilAsync(() => two.Places.ContainsKey(alphaId));
        Assert.Equal(one.Places[alphaId], two.Places[alphaId]);
        Assert.Equal(one.Places[bravoId], two.Places[bravoId]);
        Assert.NotEqual(one.Places[alphaId], one.Places[bravoId]);

        // A step by either one reaches both, cell for cell
        await StepsWestAsync(alpha, alphaId);
        await StepsWestAsync(bravo, bravoId);

        // Whoever looks at something has turned to it when the text comes, also right after another scene
        Assert.Equal(1, two.Facings[alphaId]);
        await alpha.SendInputAsync("emote waves toward the door");
        await two.UntilAsync(() => two.Text.Contains("waves toward the door"));
        Assert.Equal(2, two.Facings[alphaId]);

        // Out through the door: the one who stays sees the other go, the one who left has no scene
        await bravo.SendTextAsync("""{"type":"walk","x":2,"y":0,"exit":"north"}""");
        await one.UntilAsync(() => !one.Places.ContainsKey(bravoId));
        await two.UntilAsync(() => two.You is null);

        async Task StepsWestAsync(TestSocket walker, string id)
        {
            var from = one.Places[id];
            var to = (from.X - 1, from.Y);
            await walker.SendTextAsync("""{"type":"step","direction":"west"}""");
            await one.UntilAsync(() => one.Places[id] != from);
            await two.UntilAsync(() => two.Places[id] != from);
            Assert.Equal(to, one.Places[id]);
            Assert.Equal(to, two.Places[id]);
        }
    }

    // Keeps what a browser knows of the scene: a whole scene replaces it, an update changes it
    private sealed class SceneView(TestSocket socket)
    {
        public string? You { get; private set; }
        public Dictionary<string, (int X, int Y)> Places { get; } = new();
        public Dictionary<string, int> Facings { get; } = new();
        public string Text { get; private set; } = "";

        public async Task UntilAsync(Func<bool> done)
        {
            while (!done())
                Apply(await socket.NextAsync());
        }

        private void Apply(JsonElement message)
        {
            switch (message.GetProperty("type").GetString())
            {
                case "output":
                    Text += message.GetProperty("text").GetString();
                    break;
                case "scene":
                    var scene = message.GetProperty("scene");
                    Places.Clear();
                    You = scene.ValueKind == JsonValueKind.Null ? null : scene.GetProperty("you").GetString();
                    if (You is not null)
                        Put(scene, "entities");
                    break;
                case "scene_update":
                    Put(message, "entered");
                    Put(message, "moved");
                    Put(message, "changed");
                    if (message.TryGetProperty("left", out var left))
                        foreach (var id in left.EnumerateArray())
                            Places.Remove(id.GetString()!);
                    break;
            }
        }

        private void Put(JsonElement message, string list)
        {
            if (!message.TryGetProperty(list, out var items))
                return;

            foreach (var item in items.EnumerateArray())
            {
                var id = item.GetProperty("id").GetString()!;
                Places[id] = (item.GetProperty("x").GetInt32(), item.GetProperty("y").GetInt32());
                if (item.TryGetProperty("facing", out var facing))
                    Facings[id] = facing.GetInt32();
            }
        }
    }

    [Fact]
    public async Task AFriendWhoComesOnlineShowsInTheStateWithTheirPlace()
    {
        using var first = Browser();
        await first.PostAsync("/api/auth/register", "Alpha");
        using var second = Browser();
        await second.PostAsync("/api/auth/register", "Bravo");

        using var alpha = await first.ConnectAsync();
        var start = (await alpha.ExpectAsync("state", m => m.GetProperty("state").TryGetProperty("room", out _))).GetProperty("state");
        Assert.Equal(0, start.GetProperty("social").GetProperty("friendsOnline").GetArrayLength());

        await alpha.SendInputAsync("friends add Bravo");
        using var bravo = await second.ConnectAsync();
        await bravo.ExpectAsync("state");

        var online = (await alpha.ExpectAsync("state", m => m.GetProperty("state").GetProperty("social")
            .GetProperty("friendsOnline").GetArrayLength() == 1)).GetProperty("state").GetProperty("social").GetProperty("friendsOnline")[0];
        Assert.Equal("Bravo", online.GetProperty("name").GetString());
        Assert.Equal("The Cellar", online.GetProperty("place").GetString());
    }

    [Fact]
    public async Task QuitClosesTheConnectionAndTheNameIsFreeAgain()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        using (var first = await browser.ConnectAsync())
        {
            await first.ExpectAsync("state");
            await first.SendInputAsync("quit");
            Assert.Equal(1000, await first.ExpectCloseAsync());
        }

        using var second = await browser.ConnectAsync();
        await second.ExpectAsync("state");
    }

    [Fact]
    public async Task TheMapRemembersTheRoomsOfEarlierVisits()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        using (var first = await browser.ConnectAsync())
        {
            await first.ExpectAsync("state");
            await first.SendInputAsync("go north");
            await first.ExpectAsync("state", m => m.GetRawText().Contains("The Test Hub"));
            await first.SendInputAsync("quit");
            await first.ExpectCloseAsync();
        }

        // In the account file, so that it also outlives the server; a room that no longer exists is left out
        await new PlayerAccountService(_settings).UpdateAsync("Tester", a =>
        {
            var saved = a.State[WebStateBuilder.VisitedKey].Deserialize<List<string>>()!;
            Assert.Equal(new[] { Cellar, "Rooms/hub.cs" }, saved);
            a.State[WebStateBuilder.VisitedKey] = JsonSerializer.SerializeToElement(saved.Append("Rooms/gone.cs"));
        });

        using var second = await browser.ConnectAsync();
        var map = (await second.ExpectAsync("state", m => m.GetProperty("state").TryGetProperty("map", out _)))
            .GetProperty("state").GetProperty("map");

        Assert.Equal(new[] { "The Cellar", "The Test Hub" }, map.GetProperty("places").EnumerateArray()
            .Select(p => p.GetProperty("name").GetString()!).Order());
        Assert.Equal(1, map.GetProperty("links").GetArrayLength());
        Assert.DoesNotContain("trapdoor", map.GetRawText());
    }

    [Fact]
    public async Task APageThatIsReloadedGetsBackIn()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        using (var first = await browser.ConnectAsync())
        {
            await first.ExpectAsync("state");
            await first.CloseAsync();
        }

        using var second = await browser.ConnectAsync();
        await second.ExpectAsync("state");
    }

    [Fact]
    public async Task TheNewestBrowserTakesOver()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        using var first = await browser.ConnectAsync();
        await first.ExpectAsync("state");

        using var second = await browser.ConnectAsync();
        Assert.Equal(4003, await first.ExpectCloseAsync());
        await second.ExpectAsync("state");

        await second.SendInputAsync("look");
        await second.ExpectOutputAsync("Damp and dark.");
    }

    [Fact]
    public async Task LoggingOutEndsTheSessionAndItsConnection()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        using var socket = await browser.ConnectAsync();
        await socket.ExpectAsync("state");

        var response = await browser.Http.PostAsync("/api/auth/logout", JsonContent.Create(new { }));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1000, await socket.ExpectCloseAsync());
        Assert.Equal("{\"authenticated\":false}", await browser.Http.GetStringAsync("/api/session"));
        await Assert.ThrowsAsync<WebSocketException>(() => browser.ConnectAsync());
    }

    [Fact]
    public async Task AChangedPasswordEndsTheSession()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        await new PlayerAccountService(_settings).SetPasswordAsync("Tester", "another-pw");

        using var socket = await browser.ConnectAsync();

        Assert.Equal(4001, await socket.ExpectCloseAsync());
    }

    [Fact]
    public async Task ThePasswordCommandTellsTheClientToHideTheInput()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        using var socket = await browser.ConnectAsync();
        await socket.ExpectAsync("state");

        await socket.SendInputAsync("password");

        Assert.True((await socket.ExpectAsync("input_mode")).GetProperty("secret").GetBoolean());
    }

    [Fact]
    public async Task TheFullScreenEditorIsNotOffered()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        await new PlayerAccountService(_settings).UpdateAsync("Tester", a => a.IsWizard = true);
        using var socket = await browser.ConnectAsync();
        await socket.ExpectAsync("state");

        await socket.SendInputAsync("edit Rooms/cellar.cs");

        await socket.ExpectOutputAsync("The full-screen editor needs a terminal.");
    }

    [Fact]
    public async Task WrongPasswordsAreRefusedAndThenThrottled()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");

        var unknown = await browser.PostAsync("/api/auth/login", "Nobody", "wrong-password");
        var wrong = await browser.PostAsync("/api/auth/login", "Tester", "wrong-password");
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(await unknown.Content.ReadAsStringAsync(), await wrong.Content.ReadAsStringAsync());

        for (var i = 0; i < 3; i++)
            await browser.PostAsync("/api/auth/login", "Tester", "wrong-password");
        var throttled = await browser.PostAsync("/api/auth/login", "Tester", Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        Assert.True(throttled.Headers.RetryAfter!.Delta > TimeSpan.Zero);
    }

    [Fact]
    public async Task RegistrationFollowsTheSameRulesAsTelnet()
    {
        using var browser = Browser();

        var shortPassword = await browser.PostAsync("/api/auth/register", "Tester", "short");
        Assert.Contains("invalid_password", await shortPassword.Content.ReadAsStringAsync());
        var reserved = await browser.PostAsync("/api/auth/register", "new");
        Assert.Contains("invalid_name", await reserved.Content.ReadAsStringAsync());
        await browser.PostAsync("/api/auth/register", "Tester");
        Assert.Equal(HttpStatusCode.Conflict, (await browser.PostAsync("/api/auth/register", "tester")).StatusCode);

        await browser.PostAsync("/api/auth/register", "Second");
        await browser.PostAsync("/api/auth/register", "Third");
        var fourth = await browser.PostAsync("/api/auth/register", "Fourth");

        Assert.Equal(HttpStatusCode.TooManyRequests, fourth.StatusCode);
        Assert.Contains("registration_blocked", await fourth.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OnlyOurOwnPagesMayLogInAndConnect()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");

        browser.Origin = "http://evil.example";
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/api/auth/login", "Tester")).StatusCode);
        await Assert.ThrowsAsync<WebSocketException>(() => browser.ConnectAsync());

        browser.Origin = null;
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/api/auth/login", "Tester")).StatusCode);

        using var stranger = Browser();
        await Assert.ThrowsAsync<WebSocketException>(() => stranger.ConnectAsync());
    }

    [Fact]
    public async Task ARequestThatIsNotJsonOrTooLargeIsRefused()
    {
        using var browser = Browser();

        var form = await browser.Http.PostAsync("/api/auth/login",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "a", ["password"] = "b" }));
        var broken = await browser.Http.PostAsync("/api/auth/login", new StringContent("{", Encoding.UTF8, "application/json"));
        var large = await browser.Http.PostAsync("/api/auth/login",
            new StringContent(new string(' ', 20_000), Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, form.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, large.StatusCode);
    }

    [Fact]
    public async Task WizardCommandsAreOnlyListedForWizards()
    {
        using var browser = Browser();
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.Http.GetAsync("/api/commands")).StatusCode);
        await browser.PostAsync("/api/auth/register", "Tester");

        var names = await Names();
        Assert.Contains("look", names);
        Assert.Contains("quit", names);
        Assert.DoesNotContain("goto", names);

        await new PlayerAccountService(_settings).UpdateAsync("Tester", a => a.IsWizard = true);
        Assert.Contains("goto", await Names());

        async Task<List<string?>> Names()
        {
            using var document = JsonDocument.Parse(await browser.Http.GetStringAsync("/api/commands"));
            return document.RootElement.EnumerateArray().Select(c => c.GetProperty("name").GetString()).ToList();
        }
    }

    [Fact]
    public async Task BadMessagesAreAnsweredAndAFloodIsHeldBack()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        using var socket = await browser.ConnectAsync();
        await socket.ExpectAsync("state");

        await socket.SendTextAsync("not json");
        Assert.Equal("invalid_message", (await socket.ExpectAsync("error")).GetProperty("code").GetString());

        await socket.SendTextAsync("{\"type\":\"ping\",\"t\":7}");
        Assert.Equal(7, (await socket.ExpectAsync("pong")).GetProperty("t").GetInt32());

        for (var i = 0; i < 30; i++)
            await socket.SendInputAsync("look");
        Assert.Equal("rate_limited", (await socket.ExpectAsync("error")).GetProperty("code").GetString());

        await socket.SendTextAsync(new string('x', 9000));
        Assert.Equal(1009, await socket.ExpectCloseAsync());
    }

    [Fact]
    public async Task StoppingTheServerTellsTheBrowsersAndSavesThePlayers()
    {
        using var browser = Browser();
        await browser.PostAsync("/api/auth/register", "Tester");
        using var socket = await browser.ConnectAsync();
        await socket.ExpectAsync("state");

        var closed = socket.ExpectCloseAsync();
        _stop.Cancel();

        Assert.Equal(1001, await closed);
        await _running;
        var account = await new PlayerAccountService(_settings).LoadPlayerDataAsync("Tester");
        Assert.Equal(Cellar, StackHelper.GetBlueprintId(account!.Location!));
    }

    private TestBrowser Browser() => new(_origin);

    private sealed class TestBrowser : IDisposable
    {
        private readonly CookieContainer _cookies = new();
        private readonly string _address;
        private string? _origin;

        public TestBrowser(string address)
        {
            _address = address;
            Http = new HttpClient(new HttpClientHandler { CookieContainer = _cookies }) { BaseAddress = new Uri(address) };
            Origin = address;
        }

        public HttpClient Http { get; }

        public string? Origin
        {
            get => _origin;
            set
            {
                _origin = value;
                Http.DefaultRequestHeaders.Remove("Origin");
                if (value is not null)
                    Http.DefaultRequestHeaders.Add("Origin", value);
            }
        }

        public Task<HttpResponseMessage> PostAsync(string path, string name, string password = Password) =>
            Http.PostAsJsonAsync(path, new { name, password });

        public async Task<TestSocket> ConnectAsync()
        {
            var socket = new ClientWebSocket();
            socket.Options.Cookies = _cookies;
            if (Origin is not null)
                socket.Options.SetRequestHeader("Origin", Origin);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await socket.ConnectAsync(new Uri(_address.Replace("http", "ws") + "/ws"), timeout.Token);
            return new TestSocket(socket);
        }

        public void Dispose() => Http.Dispose();
    }

    private sealed class TestSocket(ClientWebSocket socket) : IDisposable
    {
        private readonly CancellationTokenSource _timeout = new(TimeSpan.FromSeconds(30));

        public Task SendTextAsync(string text) =>
            socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, _timeout.Token);

        public Task SendInputAsync(string line) => SendTextAsync(JsonSerializer.Serialize(new { type = "input", text = line }));

        public Task<JsonElement> ExpectAsync(string type) => ExpectAsync(type, _ => true);

        public async Task<JsonElement> ExpectAsync(string type, Func<JsonElement, bool> matches)
        {
            while (await ReadAsync() is { } message)
            {
                if (message.GetProperty("type").GetString() == type && matches(message))
                    return message;
            }

            throw new InvalidOperationException($"Closed ({(int?)socket.CloseStatus}) before a {type} message");
        }

        public async Task<JsonElement> NextAsync() =>
            await ReadAsync() ?? throw new InvalidOperationException($"Closed ({(int?)socket.CloseStatus})");

        public async Task ExpectOutputAsync(string text)
        {
            var seen = new StringBuilder();
            await ExpectAsync("output", m => seen.Append(m.GetProperty("text").GetString()).ToString().Contains(text));
        }

        public async Task<int> ExpectCloseAsync()
        {
            while (await ReadAsync() is not null)
            {
            }

            var code = (int)socket.CloseStatus!.Value;
            await CloseAsync();
            return code;
        }

        public async Task CloseAsync()
        {
            if (socket.State == WebSocketState.CloseReceived)
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", _timeout.Token);
            else if (socket.State == WebSocketState.Open)
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", _timeout.Token);
        }

        private async Task<JsonElement?> ReadAsync()
        {
            var bytes = new MemoryStream();
            var buffer = new byte[4096];
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), _timeout.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                    return null;
                bytes.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            using var document = JsonDocument.Parse(bytes.ToArray());
            return document.RootElement.Clone();
        }

        public void Dispose()
        {
            socket.Dispose();
            _timeout.Dispose();
        }
    }
}
