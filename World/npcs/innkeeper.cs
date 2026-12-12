using System;
using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>
/// Bertram Stoutbarrel - a barrel-chested innkeeper with a magnificent red beard.
/// Jovial and welcoming, proud of his dragon-slaying grandfather.
/// </summary>
public sealed class Innkeeper : NPCBase, IHasDefaultGoal, IHasDefaultNeeds
{
    // What drives this character; the driver keeps the database in line with these
    public string? DefaultGoalType => "serve_customers";
    public IReadOnlyList<(string NeedType, int Level)> DefaultNeeds => new[]
    {
        ("serve_guests", NeedLevel.Primary),
        ("keep_inn_tidy", NeedLevel.Secondary)
    };

    public override string Name => "innkeeper";
    protected override string GetDefaultDescription() =>
        "A barrel-chested man with a magnificent red beard braided into two thick ropes. " +
        "His rolled-up sleeves reveal forearms like ham hocks, and his leather apron is " +
        "stained with years of ale and cooking grease. Despite his intimidating size, " +
        "his eyes twinkle with good humor and he moves behind the bar with surprising grace.";
    public override int MaxHP => 500;

    public override IReadOnlyList<string> Aliases => new[]
    {
        "innkeeper", "bertram", "stoutbarrel", "bertram stoutbarrel",
        "barkeep", "bartender", "publican"
    };

    public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(4);

    public override void OnLoad(IMudContext ctx)
    {
        base.OnLoad(ctx);
        ctx.State.Set("name", "Bertram");
    }

    public override string? GetGreeting(IPlayer player) =>
        "Welcome to The Sleepy Dragon! I'm Bertram. What can I get you, friend?";

    private static readonly string[] IdleActions = new[]
    {
        "polishes a mug with a well-worn cloth.",
        "wipes down the bar, humming a tavern tune.",
        "stokes the fire, sending sparks up the chimney.",
        "laughs at something only he finds funny.",
        "arranges bottles behind the bar.",
        "glances up at the mounted dragon head proudly."
    };

    public override void Heartbeat(IMudContext ctx)
    {
        base.Heartbeat(ctx);

        IdleEmote(ctx, 0.05, IdleActions);
    }
}
