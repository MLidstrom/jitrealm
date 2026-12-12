using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

/// <summary>What an NPC's code says about needs and its default goal is followed by the database.</summary>
public sealed class NpcDefaultsTests
{
    private sealed class Npc : IHasDefaultNeeds, IHasDefaultGoal
    {
        public IReadOnlyList<(string NeedType, int Level)> Needs { get; set; } =
            new[] { ("hunt", NeedLevel.Primary), ("rest", NeedLevel.Secondary) };
        public string? Goal { get; set; } = "patrol";
        public int Importance { get; set; } = 50;

        public IReadOnlyList<(string NeedType, int Level)> DefaultNeeds => Needs;
        public string? DefaultGoalType => Goal;
        public int DefaultGoalImportance => Importance;
        public string? DefaultPlanTemplate => "go north|go south";
    }

    private const string Id = "npcs/x.cs#000001";

    private static async Task<bool> Sync(Npc npc, InMemoryNpcMemory mem, DictionaryStateStore state, bool force = false)
    {
        await using var system = mem.CreateSystem();
        return await NpcDefaults.SyncAsync(Id, npc, state, system, force);
    }

    [Fact]
    public async Task CreatesSurviveNeedsAndTheDefaultGoalMarkedAsCode()
    {
        var mem = new InMemoryNpcMemory();
        await Sync(new Npc(), mem, new DictionaryStateStore());

        Assert.Equal(new[] { "hunt", "rest", "survive" }, mem.Needs.Select(n => n.NeedType).Order());
        Assert.All(mem.Needs, n => Assert.Equal("code", NpcDefaults.GetSource(n.Params)));
        var goal = Assert.Single(mem.Goals);
        Assert.Equal("patrol", goal.GoalType);
        Assert.Equal("code", NpcDefaults.GetSource(goal.Params));
        Assert.True(GoalPlan.FromParams(goal.Params).HasPlan);
    }

    [Fact]
    public async Task ChangesInTheCodeReachExistingRows()
    {
        var mem = new InMemoryNpcMemory();
        var state = new DictionaryStateStore();
        var npc = new Npc();
        await Sync(npc, mem, state);

        npc.Needs = new[] { ("hunt", NeedLevel.Tertiary) };   // rest is gone, hunt changed
        npc.Importance = 10;
        await Sync(npc, mem, state);

        Assert.Equal(new[] { "hunt", "survive" }, mem.Needs.Select(n => n.NeedType).Order());
        Assert.Equal(NeedLevel.Tertiary, mem.Needs.Single(n => n.NeedType == "hunt").Level);
        Assert.Equal(10, Assert.Single(mem.Goals).Importance);
    }

    [Fact]
    public async Task TheDefaultGoalFollowsTheCodeAndKeepsItsPlanProgress_AndGoesWhenRemoved()
    {
        var mem = new InMemoryNpcMemory();
        var state = new DictionaryStateStore();
        var npc = new Npc();
        await Sync(npc, mem, state);

        var g = mem.Goals.Single();
        var plan = GoalPlan.FromParams(g.Params);
        plan.CompleteCurrentStep();
        mem.Goals[0] = g with { Params = plan.ToParams(g.Params) };
        var stepBefore = GoalPlan.FromParams(mem.Goals[0].Params).CurrentStep;

        npc.Importance = 20;
        await Sync(npc, mem, state);
        Assert.Equal(stepBefore, GoalPlan.FromParams(mem.Goals.Single().Params).CurrentStep);

        npc.Goal = null;
        await Sync(npc, mem, state);
        Assert.Empty(mem.Goals);
    }

    [Fact]
    public async Task WhatAWizardOrTheModelSetIsLeftAlone()
    {
        var mem = new InMemoryNpcMemory();
        var state = new DictionaryStateStore();
        var json = (string source) => NpcDefaults.WithSource(System.Text.Json.JsonElement.Parse("{}"), source);
        mem.Needs.Add(new NpcNeed(Id, "hunt", NeedLevel.Background, json("wizard"), "active", DateTimeOffset.UtcNow));
        mem.Needs.Add(new NpcNeed(Id, "dream", NeedLevel.Tertiary, json("llm"), "active", DateTimeOffset.UtcNow));
        mem.Goals.Add(new NpcGoal(Id, "patrol", "bob", json("wizard"), "active", 7, DateTimeOffset.UtcNow));
        mem.Goals.Add(new NpcGoal(Id, "fetch", null, json("llm"), "active", 60, DateTimeOffset.UtcNow));

        await Sync(new Npc(), mem, state);

        Assert.Equal(NeedLevel.Background, mem.Needs.Single(n => n.NeedType == "hunt").Level);
        Assert.Contains(mem.Needs, n => n.NeedType == "dream");
        Assert.Equal(7, mem.Goals.Single(g => g.GoalType == "patrol").Importance);
        Assert.Contains(mem.Goals, g => g.GoalType == "fetch");
    }

    [Fact]
    public async Task RowsWithoutAMarkThatMatchTheCodeAreTakenOver()
    {
        var mem = new InMemoryNpcMemory();
        mem.Needs.Add(new NpcNeed(Id, "hunt", NeedLevel.Background, System.Text.Json.JsonElement.Parse("{}"), "active", DateTimeOffset.UtcNow));

        await Sync(new Npc(), mem, new DictionaryStateStore());

        var hunt = mem.Needs.Single(n => n.NeedType == "hunt");
        Assert.Equal(NeedLevel.Primary, hunt.Level);
        Assert.Equal("code", NpcDefaults.GetSource(hunt.Params));
    }

    [Fact]
    public async Task NothingIsDoneAgainWhenTheCodeIsTheSame_UnlessForced()
    {
        var mem = new InMemoryNpcMemory();
        var state = new DictionaryStateStore();
        var npc = new Npc();
        await Sync(npc, mem, state);

        mem.Goals.Clear();
        await Sync(npc, mem, state);
        Assert.Empty(mem.Goals);

        await Sync(npc, mem, state, force: true);
        Assert.Single(mem.Goals);
    }

    [Fact]
    public async Task WithoutAMemorySystemTheSyncIsNotRecorded()
    {
        var state = new DictionaryStateStore();
        Assert.False(await NpcDefaults.SyncAsync(Id, new Npc(), state, null));

        var mem = new InMemoryNpcMemory();
        Assert.True(await Sync(new Npc(), mem, state));
        Assert.Single(mem.Goals);
    }
}
