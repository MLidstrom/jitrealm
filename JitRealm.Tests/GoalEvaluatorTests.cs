using System.Text.Json;
using JitRealm.Mud;
using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

public sealed class GoalEvaluatorTests
{
    private static NpcGoal Goal(string type) =>
        new("npc", type, null, JsonElement.Parse("{}"), "active", GoalImportance.Default, DateTimeOffset.UtcNow);

    [Fact]
    public async Task ReachRoom_IsCompleteWhenNpcIsInTargetRoom()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();

        var result = new ReachRoomEvaluator().Evaluate(npc, Goal("travel"), "go to test hub", world.State);

        Assert.Equal(StepEvaluationResult.Complete, result.Result);
    }

    [Fact]
    public async Task ReachRoom_IsInProgressWhenNpcIsElsewhere()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();

        var result = new ReachRoomEvaluator().Evaluate(npc, Goal("travel"), "go to bakery", world.State);

        Assert.Equal(StepEvaluationResult.InProgress, result.Result);
        Assert.Null(result.SuggestedAction); // no pathing daemon loaded
    }

    [Theory]
    [InlineData("go to test hub")]   // NPC has no location
    [InlineData("rest for a while")] // no target room in the text
    public async Task ReachRoom_IsNotApplicableWithoutLocationOrTarget(string step)
    {
        using var world = await TestWorld.CreateAsync();

        var result = new ReachRoomEvaluator().Evaluate("nowhere", Goal("travel"), step, world.State);

        Assert.Equal(StepEvaluationResult.NotApplicable, result.Result);
    }

    [Fact]
    public async Task ReachRoom_DoesNotStripLettersFromTargetName()
    {
        using var world = await TestWorld.CreateAsync();
        await world.State.Objects!.LoadAsync<IRoom>(TestWorld.Other, world.State);
        var npc = await world.SpawnLivingAsync(TestWorld.Other);

        var result = new ReachRoomEvaluator().Evaluate(npc, Goal("travel"), "visit tent", world.State);

        Assert.Equal(StepEvaluationResult.InProgress, result.Result);
    }

    [Fact]
    public async Task ReachRoom_IgnoresLeadingThe()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();

        var result = new ReachRoomEvaluator().Evaluate(npc, Goal("travel"), "go to the test hub", world.State);

        Assert.Equal(StepEvaluationResult.Complete, result.Result);
    }

    [Theory]
    [InlineData("get bread")]
    [InlineData("pick up the loaf")]
    [InlineData("buy a loaf of bread")]
    public async Task AcquireItem_IsCompleteWhenNpcCarriesItem(string step)
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();
        await world.SpawnAsync("Items/bread_loaf.cs", npc);

        var result = new AcquireItemEvaluator().Evaluate(npc, Goal("fetch"), step, world.State);

        Assert.Equal(StepEvaluationResult.Complete, result.Result);
    }

    [Fact]
    public async Task AcquireItem_IsInProgressWhenItemIsMissing()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();

        var result = new AcquireItemEvaluator().Evaluate(npc, Goal("fetch"), "get bread", world.State);

        Assert.Equal(StepEvaluationResult.InProgress, result.Result);
    }

    [Theory]
    [InlineData("sell_items", "get bread")]      // item steps depend on the goal type
    [InlineData("travel", "sing a song")]        // step without a known keyword
    public void Registry_ReturnsNullWhenNoEvaluatorApplies(string goalType, string step)
    {
        var result = GoalEvaluatorRegistry.CreateDefault().TryEvaluate("npc", Goal(goalType), step, new WorldState());

        Assert.Null(result);
    }

    [Fact]
    public async Task Registry_EvaluatesNavigationStepUnderAnyGoal()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();

        var result = GoalEvaluatorRegistry.CreateDefault()
            .TryEvaluate(npc, Goal("sell_items"), "go to test hub", world.State);

        Assert.Equal(StepEvaluationResult.Complete, result?.Result);
    }

    [Fact]
    public void Registry_SkipsNotApplicableAndReturnsBlockedFromNextEvaluator()
    {
        var registry = new GoalEvaluatorRegistry();
        registry.Register(new FixedEvaluator(StepEvaluationResult.NotApplicable));
        registry.Register(new FixedEvaluator(StepEvaluationResult.Blocked));

        var result = registry.TryEvaluate("npc", Goal("anything"), "any step", new WorldState());

        Assert.Equal(StepEvaluationResult.Blocked, result?.Result);
    }

    private sealed class FixedEvaluator(StepEvaluationResult result) : IGoalEvaluator
    {
        public IReadOnlyList<string> ApplicableGoalTypes => Array.Empty<string>();
        public IReadOnlyList<string> ApplicableStepKeywords => Array.Empty<string>();

        public StepEvaluation Evaluate(string npcId, NpcGoal goal, string stepText, WorldState state) => new(result);
    }

    private static async Task<string> NpcInInnAsync(TestWorld world)
    {
        world.Write("Rooms/inn.cs", """
            using System.Collections.Generic;
            using JitRealm.Mud;

            public sealed class Inn : IndoorRoomBase
            {
                protected override string GetDefaultName() => "The Sleepy Dragon Inn";
                protected override string GetDefaultDescription() => "An inn.";
                public override IReadOnlyList<string> Aliases => new[] { "tavern", "pub" };
                public override IReadOnlyDictionary<string, string> Exits => new Dictionary<string, string>();
            }
            """);
        await world.State.Objects!.LoadAsync<IRoom>("Rooms/inn.cs", world.State);
        return await world.SpawnLivingAsync("Rooms/inn.cs");
    }

    [Theory]
    [InlineData("go to tavern")]
    [InlineData("visit the pub")]
    [InlineData("return to the sleepy dragon inn")]
    public async Task ReachRoom_KnowsARoomByItsAliases(string step)
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await NpcInInnAsync(world);

        var result = new ReachRoomEvaluator().Evaluate(npc, Goal("travel"), step, world.State);

        Assert.Equal(StepEvaluationResult.Complete, result.Result);
    }

    [Fact]
    public async Task ReachRoom_IsStillInProgressElsewhereForAnAlias()
    {
        using var world = await TestWorld.CreateAsync();
        await NpcInInnAsync(world);
        var npc = await world.SpawnLivingAsync(); // in the hub

        var result = new ReachRoomEvaluator().Evaluate(npc, Goal("travel"), "go to tavern", world.State);

        Assert.Equal(StepEvaluationResult.InProgress, result.Result);
    }

    [Fact]
    public async Task ReachRoom_UsesThePatternThatComesFirstInTheStep()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync(); // in the hub

        // The place is what follows "visit"; "go to the test hub" is only part of the name of it
        var result = new ReachRoomEvaluator().Evaluate(npc, Goal("travel"), "visit the bakery after you go to the test hub", world.State);

        Assert.Equal(StepEvaluationResult.InProgress, result.Result);
    }

    [Fact]
    public async Task ReachRoom_DoesNotTakeABareKeywordForAPlace()
    {
        using var world = await TestWorld.CreateAsync();
        var npc = await world.SpawnLivingAsync();

        var result = new ReachRoomEvaluator().Evaluate(npc, Goal("travel"), "visit", world.State);

        Assert.Equal(StepEvaluationResult.NotApplicable, result.Result);
    }
}
