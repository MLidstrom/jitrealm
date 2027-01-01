using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>
/// Cornelius Inksworth - a fussy, bureaucratic postmaster.
/// Thin, stooped, with ink-stained fingers and wire-rimmed spectacles.
/// </summary>
public sealed class Postmaster : NPCBase, ILlmNpc, IHasDefaultGoal, IHasDefaultNeeds, IHasAppearance, IHasOutfit
{
    public string Appearance => "man_slim;skin=pale;face=4;hair=balding/white;glasses=round_glasses;top=shirt/linen;bottom=trousers/grey;feet=boots/brown";
    public IReadOnlyList<(string Blueprint, string Colour)> Outfit => new[] { ("Items/eyeshade.cs", "green") };

    // What drives this character; the driver keeps the database in line with these
    public string? DefaultGoalType => "manage_mail";
    public IReadOnlyList<(string NeedType, int Level)> DefaultNeeds => new[]
    {
        ("sort_mail", NeedLevel.Primary),
        ("maintain_order", NeedLevel.Secondary)
    };

    public override string Name => "postmaster";
    public override string? ProperName => "Cornelius";
    protected override string GetDefaultDescription() =>
        "A thin, stooped man with wire-rimmed spectacles perched on a beak-like nose. " +
        "His fingers are perpetually stained with ink, and he wears a green eyeshade that " +
        "casts his face in shadow. He peers at everything with deep suspicion, as if expecting " +
        "the world to try and send packages without proper postage.";
    public override int MaxHP => 300;

    public override IReadOnlyList<string> Aliases => new[]
    {
        "postmaster", "cornelius", "inksworth", "cornelius inksworth",
        "clerk", "postal clerk"
    };

    // === LLM configuration: Cornelius talks and emotes and stays behind his counter ===
    public NpcCapabilities Capabilities =>
        NpcCapabilities.CanSpeak |
        NpcCapabilities.CanEmote |
        NpcCapabilities.CanManipulateItems;

    public string SystemPrompt => BuildSystemPrompt();

    public Task OnRoomEventAsync(RoomEvent @event, IMudContext ctx)
        => QueueLlmEvent(@event, ctx);

    protected override string NpcIdentity => "Cornelius Inksworth, the postmaster of Millbrook";

    protected override string NpcNature =>
        "A thin, stooped man with wire-rimmed spectacles on a beak-like nose, ink-stained fingers and a green eyeshade.";

    protected override string NpcCommunicationStyle =>
        "Dry, fussy and formal, fond of rules and proper procedure. Sighs a good deal. One or two precise sentences.";

    protected override string NpcPersonality =>
        "Suspicious of everyone who might send a parcel without proper postage, yet devoted to the post: no letter has " +
        "ever been lost in his care. Secretly pleased when someone takes an interest in how the office is run.";

    protected override string NpcExamples =>
        "\"Name and business, if you please. In that order.\" or " +
        "\"*straightens a stack of forms by a hair's breadth*\" or " +
        "\"The post is a matter of trust. I do not discuss it.\"";

    protected override string NpcExtraRules =>
        "You never leave your post office. You do not fight. " +
        "You only know what a postmaster in the village of Millbrook would know. " +
        "Visitors read and send their letters at the counter themselves (mail). " +
        "Letters are private: you never say who writes to whom or what a letter says, and you do not know whether " +
        "there is one waiting for somebody. Never say that you have sent or delivered a letter. Sending a letter costs nothing: the council pays the stamp, and you put it on. " +
        $"The notice board in your office reads:\n{WrittenInRoom()}";

    // Little to decide: think about the goal now and then rather than every ten seconds
    protected override double GoalThinkIntervalSeconds => 120.0;

    public string DefaultPlanTemplate => "sort the letters|stamp the forms|straighten the pigeonholes|read through the notices";

    public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(2);

    public override void OnLoad(IMudContext ctx)
    {
        base.OnLoad(ctx);
        ctx.State.Set("name", "Cornelius");
    }

    public override string? GetGreeting(IPlayer player) =>
        "*peers over spectacles* Yes? State your business. The post office closes at sundown, you know.";

    private static readonly string[] IdleActions = new[]
    {
        "stamps a document with unnecessary force.",
        "sorts through a stack of yellowed letters.",
        "adjusts his spectacles and squints at something.",
        "mutters about improper postage.",
        "carefully aligns a stack of papers.",
        "sighs heavily at nothing in particular.",
        "peers suspiciously at a parcel."
    };

    public override void Heartbeat(IMudContext ctx)
    {
        base.Heartbeat(ctx);

        IdleEmote(ctx, 0.05, IdleActions);
    }
}
