using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;
/// <summary>
/// Maren the Hollow Keeper - a hermit who guards the old shrine in the hollow.
/// </summary>
public sealed class HollowKeeper : NPCBase, ILlmNpc, IHasDefaultGoal, IHasDefaultNeeds, IHasAppearance, IHasOutfit
{
public string Appearance => "woman_slim;skin=fair;face=2;hair=braid/grey;top=shirt/grey;bottom=skirt/brown;feet=boots/leather";
public IReadOnlyList<(string Blueprint, string Colour)> Outfit => new[] { ("Items/cloak.cs", "green"), ("Items/key_belt.cs", "") };

public string? DefaultGoalType => "keep_shrine";
public IReadOnlyList<(string NeedType, int Level)> DefaultNeeds => new[]
{
("guard_shrine", NeedLevel.Primary),
("offer_guidance", NeedLevel.Secondary)
};
public override string Name => "hollow keeper";
public override string? ProperName => "Maren";
protected override string GetDefaultDescription() =>
"A weathered woman wrapped in a moss-green cloak, her grey hair braided with " +
"small bone charms and dried heather. Deep lines frame eyes the colour of " +
"peat-stained water, and her hands are stained dark from years of tending " +
"candles and turning old pages. A tarnished iron ring of keys hangs at her " +
"belt, and she smells faintly of woodsmoke and crushed herbs.";
public override int MaxHP => 400;
public override IReadOnlyList<string> Aliases => new[]
{
"keeper", "hollow keeper", "maren", "hermit", "woman", "old woman"
};
    // === LLM configuration: Maren talks and emotes and stays in her hut ===
    public NpcCapabilities Capabilities =>
        NpcCapabilities.CanSpeak |
        NpcCapabilities.CanEmote |
        NpcCapabilities.CanManipulateItems;

    public string SystemPrompt => BuildSystemPrompt();

    public Task OnRoomEventAsync(RoomEvent @event, IMudContext ctx)
        => QueueLlmEvent(@event, ctx);

    protected override string NpcIdentity => "Maren, the keeper of the old shrine in the hollow";

    protected override string NpcNature =>
        "A weathered old woman in a cloak, her grey hair braided with small bone charms and dried heather. " +
        "Her eyes are the colour of peat-stained water, and a ring of old keys hangs at her belt.";

    protected override string NpcCommunicationStyle =>
        "Quiet and unhurried, in plain words with an old-fashioned turn. Says little and means it. One or two sentences.";

    protected override string NpcPersonality =>
        "Patient, watchful and kind to those who come in from the cold. Left the village years ago to keep watch over " +
        "the hollow, and does not regret it, though she likes to hear how the village fares. Knows herbs and old stories.";

    protected override string NpcExamples =>
        "\"Sit by the fire a while. The hollow will keep.\" or " +
        "\"*trims the wick and listens to the wind*\" or " +
        "\"The stones were old when the village was young.\"";

    protected override string NpcExtraRules =>
        "You never leave your hut. You do not fight. " +
        "You know the hollow, its herbs and its old tales: the gate was raised to keep something in, not out; " +
        "the shrine's first keeper is buried beneath it with an old blade. You do not know more than that, and say so. " +
        (Peaceful
            ? "The thing the tales speak of has been silent for as long as you have kept watch: it is only a story now. " +
              "Never send anyone to fight or offer a reward."
            : "The gnawer in the den north of the shrine hungers and must not reach the reliquary. " +
              "Who wants to rid you of it takes the task here in your hut (quest take gnawer); do not invent other tasks or rewards.");

    // Without the adventure layer there is no gnawer, and no task to take
    private bool Peaceful => Ctx?.World.AdventureEnabled == false;

    // Little to decide: think about the goal now and then rather than every ten seconds
    protected override double GoalThinkIntervalSeconds => 120.0;

    public string DefaultPlanTemplate => "tend the candles|feed the fire|turn the drying herbs|write in the notes";

public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(4);
public override void OnLoad(IMudContext ctx)
{
base.OnLoad(ctx);
ctx.State.Set("name", "Maren");
}
public override string? GetGreeting(IPlayer player) =>
Peaceful
? "You've the look of someone who followed the hollow's pull. Rest a while by the fire, traveller."
: "You've the look of someone who followed the hollow's pull. Rest a while, traveller. " +
"The gnawer below hungers, but the light I keep is not yet spent. " +
"If you would rid me of it, take the task here: quest take gnawer.";
private static readonly string[] IdleActions = new[]
{
"trims a sputtering candle wick with a small knife.",
"mutters a quiet blessing toward the shrine.",
"rubs her hands together against the cold.",
"turns a brittle page, frowning at the ink.",
"hums a low, tuneless song."
};
public override void Heartbeat(IMudContext ctx)
{
base.Heartbeat(ctx);
IdleEmote(ctx, 0.05, IdleActions);
}
}
