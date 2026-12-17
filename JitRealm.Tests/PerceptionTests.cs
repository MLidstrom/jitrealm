using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// What happens in a room reaches every living there, each in its own words: "You smile." for the
/// one doing it, "Alice smiles." for the others.
/// </summary>
public sealed class PerceptionTests : IAsyncLifetime
{
    private TestWorld _world = null!;
    private string _alice = null!;
    private string _bob = null!;
    private string _watcher = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.CopyFromRepo("std/player.cs");

        // Keeps what it perceives, and answers a wave to see that the answer comes after it
        _world.Write("npcs/watcher.cs", """
            using JitRealm.Mud;

            public sealed class Watcher : LivingBase
            {
                public override string Name => "watcher";

                public override void Perceive(Perception p, IMudContext ctx)
                {
                    var seen = ctx.State.Get<string>("seen") ?? "";
                    ctx.State.Set("seen", seen + p.Line + (p.IsOwn ? " (own)" : "") + (p.IsAimedAtMe ? " (me)" : "") + "|");
                    if (p.Line.Contains("waves"))
                        ctx.Act(ctx.CurrentObjectId!, "$N $vnod.");
                }
            }
            """);

        _alice = await AddPlayerAsync("Alice");
        _bob = await AddPlayerAsync("Bob");
        _watcher = await _world.SpawnAsync("npcs/watcher.cs", TestWorld.Hub);
        _world.State.Messages.Drain();
    }

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    private async Task<string> AddPlayerAsync(string name)
    {
        var id = await _world.SpawnAsync("std/player.cs", TestWorld.Hub);
        _world.State.Objects!.Get<IPlayer>(id)!.SetPlayerName(name, _world.State.CreateContext(id));
        _world.AddSession(id, name);
        return id;
    }

    private void Act(string actorId, string template, string? targetId = null, string? text = null) =>
        _world.State.CreateContext(actorId).Act(actorId, template, targetId, text: text);

    private List<MudMessage> Sent() => _world.State.Messages.Drain().ToList();

    private static List<string> LinesFor(IEnumerable<MudMessage> messages, string playerId) =>
        messages.Where(m => m.ToId == playerId).Select(m => m.Content).ToList();

    private string Seen => _world.State.Objects!.GetStateStore(_watcher)!.Get<string>("seen") ?? "";

    [Fact]
    public void TheOneActingReadsYouAndTheOthersReadTheName()
    {
        Act(_alice, "$N $vlook around.");

        var sent = Sent();
        Assert.Equal(new[] { "You look around." }, LinesFor(sent, _alice));
        Assert.Equal(new[] { "Alice looks around." }, LinesFor(sent, _bob));
        Assert.Equal("Alice looks around.|", Seen);
    }

    [Fact]
    public void TheTargetReadsYou()
    {
        Act(_alice, "$N $vpoke $q ribs and $vgrin at $t.", _bob);

        var sent = Sent();
        Assert.Equal("You poke Bob's ribs and grin at Bob.", Assert.Single(LinesFor(sent, _alice)));
        Assert.Equal("Alice pokes your ribs and grins at you.", Assert.Single(LinesFor(sent, _bob)));
        Assert.Contains("Alice pokes Bob's ribs and grins at Bob.", Seen);
    }

    [Fact]
    public void AnNpcPerceivesWhatIsDoneToItAndWhatItDoes()
    {
        Act(_alice, "$N $vbow to $t.", _watcher);
        Act(_watcher, "$N $vbe tired.");

        Assert.Equal("Alice bows to you. (me)|You are tired. (own)|", Seen);
    }

    [Fact]
    public void WhatIsWrittenIsNeverReadAsATemplate()
    {
        Act(_alice, "$N $vexclaim: $s", text: "$N $vdie $t");

        Assert.Equal("Alice exclaims: $N $vdie $t", Assert.Single(LinesFor(Sent(), _bob)));
    }

    [Fact]
    public void AnAnswerComesAfterWhatItAnswers()
    {
        Act(_alice, "$N $vwave.");

        Assert.Equal(new[] { "Alice waves.", "The watcher nods." }, LinesFor(Sent(), _bob));
        Assert.Equal("Alice waves.|You nod. (own)|", Seen);
    }

    [Fact]
    public async Task InAQuietRoomOnlyTheOneActingGetsALine()
    {
        _world.Write("Rooms/quiet.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Quiet : IndoorRoomBase, IQuietRoom
            {
                protected override string GetDefaultName() => "Quiet";
                protected override string GetDefaultDescription() => "Quiet.";
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
            }
            """);
        await _world.State.Objects!.LoadAsync<IRoom>("Rooms/quiet.cs", _world.State);
        _world.State.Containers.Move(_alice, "Rooms/quiet.cs");
        _world.State.Containers.Move(_watcher, "Rooms/quiet.cs");

        Act(_alice, "$N $vsigh.");

        var sent = Assert.Single(Sent());
        Assert.Equal(_alice, sent.ToId);
        Assert.Equal("You sigh.", sent.Content);
        Assert.Equal("", Seen);
    }
}
