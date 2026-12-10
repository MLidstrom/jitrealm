using System.Reflection;
using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Changing source files while the world runs, base classes included.
/// </summary>
public sealed class WorldReloadTests : IAsyncLifetime
{
    private const string Rock = "Items/rock.cs";
    private const string Greeter = "std/greeter.cs";

    private TestWorld _world = null!;

    private ObjectManager Objects => _world.State.Objects!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.Write(Greeter, GreeterBase("hello"));
        _world.Write(Rock, RockSource("A grey rock."));

        // A new base class file joins the library that is already running
        var added = await Objects.ApplySourceChangesAsync([Greeter], _world.State);
        Assert.Empty(added.Errors);
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private static string GreeterBase(string greeting) => $$"""
        using JitRealm.Mud;
        using JitRealm.World.Std;

        public abstract class GreeterBase : ItemBase
        {
            protected virtual string Greeting => "{{greeting}}";
            protected override string GetDefaultShortDescription() => Greeting;
        }
        """;

    private static string RockSource(string description) => $$"""
        public sealed class Rock : GreeterBase
        {
            [JitRealm.Mud.KeepOnReload] private int _kicks;
            private int _forgotten;
            public void Kick() { _kicks++; _forgotten++; }
            public override int Weight => _kicks * 10 + _forgotten;
            protected override string GetDefaultDescription() => "{{description}}";
        }
        """;

    private Task<string> SpawnRockAsync() => _world.SpawnAsync(Rock, TestWorld.Hub);

    private IItem Item(string id) => Objects.Get<IItem>(id)!;

    private static void Kick(IItem rock) => rock.GetType().GetMethod("Kick")!.Invoke(rock, null);

    [Fact]
    public async Task AnEditedFileChangesTheObjectsThatAlreadyExist()
    {
        var id = await SpawnRockAsync();
        Objects.GetStateStore(id)!.Set("amount", 7);

        _world.Write(Rock, RockSource("A mossy rock."));
        var result = await Objects.ApplySourceChangesAsync([Rock], _world.State);

        Assert.Empty(result.Errors);
        Assert.Equal("A mossy rock.", Item(id).Description);
        Assert.Equal(7, Objects.GetStateStore(id)!.Get<int>("amount"));
    }

    [Fact]
    public async Task AnEditedBaseClassReachesEveryObjectBuiltOnIt()
    {
        var id = await SpawnRockAsync();

        _world.Write(Greeter, GreeterBase("good evening"));
        var result = await Objects.ApplySourceChangesAsync([Greeter], _world.State);

        Assert.Empty(result.Errors);
        Assert.Equal("good evening", Item(id).ShortDescription);
        Assert.Contains(Rock, result.Reloaded);
        // Loaded rooms and new clones work with the new base classes too
        Assert.NotNull(Objects.Get<IRoom>(TestWorld.Hub));
        Assert.Equal("good evening", Item(await SpawnRockAsync()).ShortDescription);
    }

    [Fact]
    public async Task OnlyMarkedFieldsFollowAReload()
    {
        var id = await SpawnRockAsync();
        Kick(Item(id));

        _world.Write(Greeter, GreeterBase("good evening"));
        await Objects.ApplySourceChangesAsync([Greeter], _world.State);

        Assert.Equal(10, Item(id).Weight);
    }

    [Fact]
    public async Task ABrokenFileLeavesTheOldVersionRunning()
    {
        var id = await SpawnRockAsync();

        _world.Write(Rock, "this is not C#");
        var result = await Objects.ApplySourceChangesAsync([Rock], _world.State);

        Assert.NotEmpty(result.Errors);
        Assert.Empty(result.Reloaded);
        Assert.Equal("A grey rock.", Item(id).Description);
    }

    [Fact]
    public async Task ABaseClassChangeThatBreaksABlueprintChangesNothingUntilBothFit()
    {
        var id = await SpawnRockAsync();

        // Greeting is renamed in the base class while the rock still overrides the old name
        var rock = RockSource("A grey rock.").Replace("public void Kick()", "protected override string Greeting => \"yo\";\n    public void Kick()");
        _world.Write(Rock, rock);
        await Objects.ApplySourceChangesAsync([Rock], _world.State);
        _world.Write(Greeter, GreeterBase("hello").Replace("Greeting", "Salute"));

        var refused = await Objects.ApplySourceChangesAsync([Greeter], _world.State);

        Assert.NotEmpty(refused.Errors);
        Assert.Equal("yo", Item(id).ShortDescription);

        _world.Write(Rock, rock.Replace("Greeting", "Salute"));
        var accepted = await Objects.ApplySourceChangesAsync([Rock], _world.State);

        Assert.Empty(accepted.Errors);
        Assert.Equal("yo", Item(id).ShortDescription);
        Assert.Contains("std/", accepted.Reloaded);
    }

    [Fact]
    public async Task AnUntouchedFileIsNotRebuilt()
    {
        var id = await SpawnRockAsync();
        var before = Item(id);

        var result = await Objects.ApplySourceChangesAsync([Rock, Greeter], _world.State);

        Assert.Empty(result.Reloaded);
        Assert.Same(before, Item(id));
    }

    [Fact]
    public async Task TheWatcherAppliesASavedFile()
    {
        var id = await SpawnRockAsync();
        using var watcher = new WorldWatcher(_world.Root);

        _world.Write(Rock, RockSource("A wet rock."));

        WorldReloadResult? result = null;
        for (var i = 0; i < 100 && result is null; i++)
        {
            await Task.Delay(50);
            result = await watcher.ApplyAsync(_world.State);
        }

        Assert.NotNull(result);
        Assert.Equal("A wet rock.", Item(id).Description);
    }

    [Fact]
    public async Task ARunningDaemonIsReplacedInTheRegistry()
    {
        const string Daemon = "daemons/echo_d.cs";
        static string Source(string text) => $$"""
            public sealed class EchoD : DaemonBase
            {
                public override string DaemonId => "ECHO_D";
                public override string Description => "{{text}}";
            }
            """;
        _world.Write(Daemon, Source("one"));
        await _world.State.LoadDaemonAsync(Daemon);

        _world.Write(Daemon, Source("two"));
        await Objects.ApplySourceChangesAsync([Daemon], _world.State);

        Assert.Equal("two", ((IMudObject)_world.State.Daemons.Get("ECHO_D")!).Description);
    }
}
