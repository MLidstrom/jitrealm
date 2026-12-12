using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Goal, plan and step markup in LLM responses.
/// </summary>
public sealed class NpcGoalMarkupTests : IAsyncLifetime
{
    private readonly InMemoryNpcMemory _memory = new();
    private TestWorld _world = null!;
    private string _npc = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _world.Write("npcs/trader.cs", """
            using JitRealm.Mud;
            using JitRealm.Mud.AI;

            public sealed class Trader : LivingBase, IHasDefaultGoal
            {
                public override string Name => "trader";
                public string DefaultGoalType => "sell_items";
                public string DefaultPlanTemplate => "greet|sell";
            }
            """);
        _world.State.MemorySystem = _memory.CreateSystem();
        _npc = await _world.SpawnAsync("npcs/trader.cs", TestWorld.Hub);
        _memory.Goals.Clear();
    }

    public async Task DisposeAsync()
    {
        await _world.State.MemorySystem!.DisposeAsync();
        _world.Dispose();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("101")]
    public async Task TheGoalCommandRefusesAnImportanceOutsideTheRange(string importance)
    {
        var wizard = await _world.SpawnLivingAsync();

        await _world.RunAsync(new JitRealm.Mud.Commands.Wizard.GoalCommand(), wizard, $"goal trader patrol {importance}");

        Assert.Empty(_memory.Goals);
        Assert.Contains("Importance must be between 1 and 100.", _world.Output);
    }

    private Task RespondAsync(string response) =>
        new NpcCommandExecutor(_world.State, new SystemClock())
            .ExecuteLlmResponseAsync(_npc, response, canSpeak: true, canEmote: true);

    private void AddGoal(string type, string? plan = null, int importance = GoalImportance.Default) =>
        _memory.Goals.Add(new NpcGoal(
            _npc, type, null,
            plan is null ? JsonElement.Parse("{}") : GoalPlan.FromSteps(plan).ToParams(),
            "active", importance, DateTimeOffset.UtcNow));

    private GoalPlan PlanOf(string type) => GoalPlan.FromParams(_memory.Goals.Single(g => g.GoalType == type).Params);

    private string[] GoalTypes => _memory.Goals.Select(g => g.GoalType).Order().ToArray();

    [Fact]
    public async Task ADefaultGoalWhosePlanIsFinishedByTheDriverComesBackWithItsPlan()
    {
        AddGoal("sell_items", "only step");
        var ctx = new MudContext(_world.State, new SystemClock()) { State = new DictionaryStateStore(), CurrentObjectId = _npc };

        Assert.True(await ctx.AdvanceGoalStepAsync("sell_items"));

        var goal = Assert.Single(_memory.Goals);
        Assert.Equal("sell_items", goal.GoalType);
        Assert.Equal(["greet", "sell"], GoalPlan.FromParams(goal.Params).Steps);
        Assert.Equal(0, GoalPlan.FromParams(goal.Params).CurrentStep);
    }

    [Fact]
    public async Task AGoalThatIsNotTheDefaultStaysGoneWhenItsPlanIsFinished()
    {
        AddGoal("patrol", "only step");
        var ctx = new MudContext(_world.State, new SystemClock()) { State = new DictionaryStateStore(), CurrentObjectId = _npc };

        Assert.True(await ctx.AdvanceGoalStepAsync("patrol"));

        Assert.Empty(_memory.Goals);
    }

    [Fact]
    public async Task Goal_IsSetWithTarget()
    {
        await RespondAsync("[goal:Help_Customer alice]");

        var goal = Assert.Single(_memory.Goals);
        Assert.Equal(("help_customer", "alice", GoalImportance.Default), (goal.GoalType, goal.TargetPlayer, goal.Importance));
    }

    [Fact]
    public async Task Goal_IgnoresTheSurvivalDrive()
    {
        await RespondAsync("[goal:survive]");

        Assert.Empty(_memory.Goals);
    }

    [Theory]
    [InlineData("[goal:[50] socialize]")]
    [InlineData("[goal:50 socialize]")]
    [InlineData("[goal:type]")]
    public async Task Goal_IgnoresTextCopiedFromThePrompt(string response)
    {
        await RespondAsync(response);

        Assert.Empty(_memory.Goals);
    }

    [Theory]
    [InlineData("[plan:step1|step2|step3]")]
    [InlineData("[plan:guard:step 1|report]")]
    [InlineData("[plan:look around|...]")]
    public async Task Plan_IgnoresPlaceholderSteps(string response)
    {
        AddGoal("guard", "keep watch");

        await RespondAsync(response);

        Assert.Equal("keep watch", Assert.Single(PlanOf("guard").Steps));
    }

    [Theory]
    [InlineData("[goal:done sell_items]", new[] { "guard", "sell_items" })] // default is restored
    [InlineData("[goal:clear guard]", new[] { "sell_items" })]
    [InlineData("[goal:clear]", new[] { "sell_items" })]
    [InlineData("[goal:none]", new[] { "sell_items" })]
    public async Task Goal_ClearRestoresTheDefault(string response, string[] expected)
    {
        AddGoal("sell_items");
        AddGoal("guard");

        await RespondAsync(response);

        Assert.Equal(expected, GoalTypes);
    }

    [Fact]
    public async Task Plan_GoesToTopGoalUnlessOneIsNamed()
    {
        AddGoal("urgent", importance: GoalImportance.Urgent);
        AddGoal("guard");

        await RespondAsync("[plan:a|b]");
        await RespondAsync("[plan:guard:c|d|e]");

        Assert.Equal(2, PlanOf("urgent").Steps.Count);
        Assert.Equal(3, PlanOf("guard").Steps.Count);
    }

    [Theory]
    [InlineData("[step:done]")]
    [InlineData("[step:skip]")]
    [InlineData("[step:guard:done]")]
    public async Task Step_AdvancesThePlan(string response)
    {
        AddGoal("guard", "look around|report");

        await RespondAsync(response);

        Assert.Equal("report", PlanOf("guard").CurrentStepText);
    }

    [Theory]
    [InlineData("[goal:done urgent] [step:done]")]
    [InlineData("[goal:done urgent] [step:urgent:done]")]
    [InlineData("[goal:clear] [step:done]")]
    public async Task Step_SentWithAClearedGoalLeavesTheNextOneAlone(string response)
    {
        AddGoal("urgent", "report", GoalImportance.Urgent);
        AddGoal("sell_items", "greet|sell");

        await RespondAsync(response);

        Assert.Equal("greet", PlanOf("sell_items").CurrentStepText);
    }

    [Fact]
    public async Task Step_CompletingTheLastStepClearsTheGoal()
    {
        AddGoal("guard", "report");

        await RespondAsync("[step:done]");

        Assert.Empty(_memory.Goals);
    }

    [Fact]
    public async Task Step_CompletingTheDefaultPlanRestoresItFromTheTemplate()
    {
        AddGoal("sell_items", "sell");

        await RespondAsync("[step:done]");

        Assert.Equal("greet", PlanOf("sell_items").CurrentStepText);
    }

    [Fact]
    public async Task Goal_SetAgainKeepsItsPlanImportanceAndTarget()
    {
        _memory.Goals.Add(new NpcGoal(
            _npc, "guard", "alice", GoalPlan.FromSteps("look around|report").ToParams(),
            "active", GoalImportance.Urgent, DateTimeOffset.UtcNow));

        await RespondAsync("[goal:guard]");

        var goal = Assert.Single(_memory.Goals);
        Assert.Equal(("alice", GoalImportance.Urgent, 2), (goal.TargetPlayer, goal.Importance, PlanOf("guard").Steps.Count));
    }

    [Fact]
    public async Task Goal_SetAgainWithANewTargetChangesOnlyTheTarget()
    {
        _memory.Goals.Add(new NpcGoal(
            _npc, "guard", "alice", GoalPlan.FromSteps("look around|report").ToParams(),
            "active", GoalImportance.Urgent, DateTimeOffset.UtcNow));

        await RespondAsync("[goal:guard bob]");

        var goal = Assert.Single(_memory.Goals);
        Assert.Equal(("bob", GoalImportance.Urgent, 2), (goal.TargetPlayer, goal.Importance, PlanOf("guard").Steps.Count));
    }

    [Fact]
    public async Task Step_SkippingTheLastStepClearsTheGoal()
    {
        AddGoal("guard", "look around|report");

        await RespondAsync("[step:done]");
        await RespondAsync("[step:skip]");

        Assert.Empty(_memory.Goals);
    }
}
