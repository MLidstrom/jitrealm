using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

public sealed class NpcHistoryTests
{
    private static NpcEvent Entry(string text, DateTimeOffset at, string kind = "speech", string npc = "npcs/a.cs#000001", string? actor = null) =>
        new(npc, at, kind, actor, null, null, text);

    [Fact]
    public async Task TheSameLineRightAwayIsOneRowAndOldRowsAreNotShown()
    {
        using var world = await TestWorld.CreateAsync();
        var history = world.State.History;
        var now = world.State.Clock.Now;

        history.Record(Entry("Mats says: long ago", now.AddDays(-8)));
        history.Record(Entry("Mats looks at you.", now.AddSeconds(-100)));
        history.Record(Entry("Mats looks at you.", now.AddSeconds(-90)));
        history.Record(Entry("Mats looks at you.", now));

        Assert.Equal(2, history.Recent("npcs/a.cs#000001", 50).Count);
        Assert.Empty(history.Recent("npcs/b.cs#000001", 50));
    }

    [Fact]
    public async Task WhatAnNpcHeardIsThereAfterARestart()
    {
        var memory = new InMemoryNpcMemory();
        var at = DateTimeOffset.UtcNow.AddMinutes(-5);
        using (var world = await TestWorld.CreateAsync())
        {
            await using var system = memory.CreateSystem();
            world.State.MemorySystem = system;
            world.State.History.Record(Entry("Mats says: remember me", at));
        }

        using var restarted = await TestWorld.CreateAsync();
        await using var again = memory.CreateSystem();
        restarted.State.MemorySystem = again;
        await restarted.State.History.LoadAsync();

        var row = Assert.Single(restarted.State.History.Recent("npcs/a.cs#000001", 50));
        Assert.Equal("Mats says: remember me", row.Text);
        Assert.Equal(at, row.OccurredAt);
    }

    [Fact]
    public async Task ErasingAPlayerTakesEveryRowAboutThemFromMemoryAndStore()
    {
        var memory = new InMemoryNpcMemory();
        using var world = await TestWorld.CreateAsync();
        await using var system = memory.CreateSystem();
        world.State.MemorySystem = system;
        var now = world.State.Clock.Now;
        world.State.History.Record(Entry("Mats says: hi", now, actor: "Mats"));
        world.State.History.Record(Entry("Eve says: where is mats?", now));
        world.State.History.Record(Entry("Eve says: Matsson is here", now));

        Assert.Equal(2, await world.State.History.ErasePlayerAsync("Mats"));

        Assert.Single(world.State.History.Recent("npcs/a.cs#000001", 50));
        Assert.Single(memory.Events);
    }

    [Fact]
    public void ThePromptEndsItsListsWithWhatHappenedLast()
    {
        var context = new NpcContext
        {
            NpcId = "npcs/a.cs#000001",
            NpcName = "a",
            CurrentHP = 1,
            MaxHP = 1,
            InCombat = false,
            CombatTargetId = null,
            CombatTargetName = null,
            Inventory = [],
            RoomId = "r",
            RoomName = "R",
            RoomDescription = "",
            RoomExits = [],
            PlayersInRoom = [],
            NpcsInRoom = [],
            ItemsInRoom = [],
            LocalRoomCommands = [],
            Now = "today 12:00:00",
            RecentEvents = ["[today 11:59:00] first", "[today 11:59:30] second"],
            LongTermMemories = ["[yesterday 10:00] old one"],
            RecentSpeech = ["said last", "said first"]
        };

        var text = context.BuildEnvironmentDescription();

        Assert.True(text.IndexOf("old one", StringComparison.Ordinal) < text.IndexOf("] first", StringComparison.Ordinal));
        Assert.True(text.IndexOf("] first", StringComparison.Ordinal) < text.IndexOf("] second", StringComparison.Ordinal));
        Assert.True(text.IndexOf("said first", StringComparison.Ordinal) < text.IndexOf("said last", StringComparison.Ordinal));
        Assert.Contains("It is now today 12:00:00.", text);
    }

    [Fact]
    public async Task TheRepetitionGuardReadsWhatTheNpcSaidAndDid()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = "npcs/a.cs#000001";
        var now = world.State.Clock.Now;
        world.State.History.Record(Entry("You say: Welcome, traveller!", now, NpcEventKind.OwnSpeech));
        world.State.History.Record(Entry("You emote: waves warmly", now, NpcEventKind.OwnEmote));

        var recent = world.State.NpcRecentActions;

        Assert.True(recent.IsSpeechTooSimilar(npc, "welcome traveller"));
        Assert.True(recent.IsEmoteTooSimilar(npc, "waves warmly"));
        Assert.False(recent.IsSpeechTooSimilar(npc, "the bread is fresh today"));
        Assert.Equal(["Welcome, traveller!"], recent.GetRecentSpeech(npc));
    }

    [Fact]
    public void TimesAreGivenByDayAndClock()
    {
        var now = new DateTimeOffset(new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Local));

        Assert.Equal("today 09:30:00", NpcHistory.When(now.AddHours(-2.5), now));
        Assert.Equal("today 11:59:40", NpcHistory.When(now.AddSeconds(-20), now));
        Assert.Equal("yesterday 18:42", NpcHistory.When(new DateTimeOffset(new DateTime(2026, 12, 16, 18, 42, 0, DateTimeKind.Local)), now));
        Assert.Equal("14 Dec 08:00", NpcHistory.When(new DateTimeOffset(new DateTime(2026, 12, 14, 8, 0, 0, DateTimeKind.Local)), now));
    }
}
