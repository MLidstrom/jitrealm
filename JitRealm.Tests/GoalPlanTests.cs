using JitRealm.Mud.AI;
using Xunit;

namespace JitRealm.Tests;

public sealed class GoalPlanTests
{
    [Fact]
    public void SkippingTheLastStepEndsThePlan()
    {
        var plan = GoalPlan.FromSteps("a|b|c");
        plan.CompleteCurrentStep();
        plan.CompleteCurrentStep();

        var more = plan.SkipCurrentStep();

        Assert.False(more);
        Assert.True(plan.IsComplete);
        Assert.Null(plan.CurrentStepText);
    }

    [Fact]
    public void ASkippedStepIsNotCameBackTo()
    {
        var plan = GoalPlan.FromSteps("a|b|c");
        plan.SkipCurrentStep();
        plan.CompleteCurrentStep();

        Assert.Equal("c", plan.CurrentStepText);

        plan.CompleteCurrentStep();

        Assert.True(plan.IsComplete);
    }

    [Fact]
    public void ABlockedLastStepDoesNotKeepThePlanOpen()
    {
        var plan = GoalPlan.FromSteps("a|b");
        plan.CompleteCurrentStep();

        // What the evaluator does every tick when the last step cannot be done
        plan.SkipCurrentStep();
        plan.SkipCurrentStep();

        Assert.True(plan.IsComplete);
        Assert.Null(plan.CurrentStepText);
    }

    [Fact]
    public void SkippedStepsSurviveBeingStored()
    {
        var plan = GoalPlan.FromSteps("a|b|c");
        plan.SkipCurrentStep();

        var stored = GoalPlan.FromParams(plan.ToParams());

        Assert.Equal(new[] { 0 }, stored.SkippedSteps.ToArray());
        Assert.Equal("b", stored.CurrentStepText);
    }

    [Fact]
    public void APlanStoredBeforeSkippedStepsExistedIsStillRead()
    {
        var old = System.Text.Json.JsonElement.Parse(
            """{"plan":{"steps":["a","b"],"currentStep":1,"completedSteps":[0]}}""");

        var plan = GoalPlan.FromParams(old);

        Assert.Empty(plan.SkippedSteps);
        Assert.Equal("b", plan.CurrentStepText);
        Assert.False(plan.IsComplete);
    }

    [Fact]
    public void SkippingAFinishedPlanDoesNotOpenItAgain()
    {
        var plan = GoalPlan.FromSteps("a");
        plan.CompleteCurrentStep();

        Assert.False(plan.SkipCurrentStep());
        Assert.True(plan.IsComplete);
        Assert.Null(plan.CurrentStepText);
    }
}
