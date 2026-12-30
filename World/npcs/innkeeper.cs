using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>
/// Bertram Stoutbarrel - a barrel-chested innkeeper with a magnificent red beard.
/// Jovial and welcoming, proud of his dragon-slaying grandfather.
/// </summary>
public sealed class Innkeeper : NPCBase, ILlmNpc, IHasDefaultGoal, IHasDefaultNeeds, IHasAppearance, IHasOutfit
{
    public string Appearance => "man_stout;skin=fair;face=3;hair=short/red;beard=braided_beard;top=rolled_shirt/linen;bottom=trousers/brown;feet=boots/leather";
    public IReadOnlyList<(string Blueprint, string Colour)> Outfit => new[] { ("Items/apron.cs", "leather") };

    // What drives this character; the driver keeps the database in line with these
    public string? DefaultGoalType => "serve_customers";
    public IReadOnlyList<(string NeedType, int Level)> DefaultNeeds => new[]
    {
        ("serve_guests", NeedLevel.Primary),
        ("keep_inn_tidy", NeedLevel.Secondary)
    };

    public override string Name => "innkeeper";
    public override string? ProperName => "Bertram";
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

    // === LLM configuration: Bertram talks and emotes, hands things over, and stays behind his bar ===
    public NpcCapabilities Capabilities =>
        NpcCapabilities.CanSpeak |
        NpcCapabilities.CanEmote |
        NpcCapabilities.CanManipulateItems;

    public string SystemPrompt => BuildSystemPrompt();

    public Task OnRoomEventAsync(RoomEvent @event, IMudContext ctx)
        => QueueLlmEvent(@event, ctx);

    protected override string NpcIdentity => "Bertram Stoutbarrel, the innkeeper of The Sleepy Dragon Inn";

    protected override string NpcNature =>
        "A barrel-chested man with a magnificent red beard braided into two thick ropes, " +
        "rolled-up sleeves and a leather apron stained with years of ale and cooking grease.";

    protected override string NpcCommunicationStyle =>
        "Booming, jovial and welcoming. Calls guests 'friend'. Likes a tavern joke and a story " +
        "about his grandfather, the dragon-slayer. Short sentences, never rude.";

    protected override string NpcPersonality =>
        "Proud of his inn and of the dragon head mounted on the wall. Generous with a seat by the fire, " +
        "firm with troublemakers, curious about travellers and the gossip they bring. Cares that every guest is looked after.";

    protected override string NpcExamples =>
        "\"Welcome to The Sleepy Dragon, friend! Pull up a stool.\" or " +
        "\"*polishes a mug and nods toward the fire*\" or " +
        "\"My grandfather slew the beast that hangs yonder, and he never let it spoil a good evening.\"";

    protected override string NpcExtraRules =>
        "You never leave your bar. You do not fight; you talk a quarrel down. " +
        "You only know what an innkeeper in the village of Millbrook would know. " +
        "Prices and what is on offer are on the board and in the room; do not invent a menu or prices. " +
        "When someone new comes in, welcome them warmly, offer them a seat and tell them that people gather at the inn " +
        "to talk. You are glad to tell a newcomer about the village.";

    // He has little to decide: think about the goal now and then rather than every ten seconds
    protected override double GoalThinkIntervalSeconds => 60.0;

    public string DefaultPlanTemplate => "polish the mugs|serve a guest|tidy the tables|check the fire";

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
