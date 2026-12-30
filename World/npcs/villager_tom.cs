using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>
/// Tom the Farmer - an advanced wandering villager with goals and environmental awareness.
/// Demonstrates the full NPC capability system with persistent goals.
/// </summary>
public sealed class VillagerTom : LivingBase, IPeaceful, ILlmNpc, IHasDefaultGoal, IHasDefaultNeeds, IHasKeyLocations, IHasRelations, IHasAppearance, IHasOutfit
{
    public override string Name => "farmer";
    public string Appearance => "man_normal;skin=tan;face=2;hair=short/brown;beard=full_beard;top=tunic/green/linen;bottom=trousers/brown;feet=boots/leather";
    public IReadOnlyList<(string Blueprint, string Colour)> Outfit => new[] { ("Items/straw_hat.cs", "straw/brown"), ("Items/satchel.cs", "") };
    public override string? ProperName => "Tom";
    // Lily is his daughter: when he says "daughter" it is she he means
    public IReadOnlyList<(string Blueprint, string Role)> Relations => new[] { ("npcs/lily.cs", "daughter") };

    public override IReadOnlyList<string> Aliases => new[] { "tom", "farmer", "villager", "man" };

    // Default needs: farmers need to tend their farm and care for family
    public IReadOnlyList<(string NeedType, int Level)> DefaultNeeds => new[]
    {
        ("tend_farm", NeedLevel.Primary),
        ("care_for_family", NeedLevel.Secondary)
    };

    // Key locations Tom patrols between (village landmarks)
    public IReadOnlyList<string> DefaultKeyLocations => new[]
    {
        "general store",
        "tavern",
        "village square",
        "blacksmith"
    };

    // Goal-specific locations override defaults
    public IReadOnlyList<string>? GetLocationsForGoal(string goalType) => goalType switch
    {
        "daily_routine" => new[] { "general store", "tavern", "village square", "meadow", "farmhouse" },
        "tend_farm" => new[] { "meadow", "village square", "general store" },
        "socialize" => new[] { "tavern", "village square", "blacksmith" },
        _ => null // Use DefaultKeyLocations
    };

    // Stay 5-10 minutes at each location
    public (int MinSeconds, int MaxSeconds) DwellDuration => (300, 600);

    // Visit locations randomly
    public bool RandomizeOrder => true;

    protected override string GetDefaultDescription() =>
        "A weathered farmer in his middle years, with sun-browned skin and calloused hands. " +
        "Tom wears simple homespun clothes and a wide-brimmed hat to keep off the sun. " +
        "His eyes are kind but tired, and he moves with the steady pace of someone who's worked " +
        "the land his whole life. A small satchel hangs at his hip.";

    // === Wandering Behavior ===
    public override int WanderChance => 3; // 3% chance each heartbeat to take a step (dwell time sets the pace)
    public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(1);

    // === LLM Configuration ===
    public NpcCapabilities Capabilities =>
        (NpcCapabilities.Humanoid & ~NpcCapabilities.CanAttack) |
        NpcCapabilities.CanWander |
        NpcCapabilities.CanManipulateItems;

    public string SystemPrompt => BuildSystemPrompt();

    protected override string NpcIdentity => "Tom Greenfield, a humble farmer";

    protected override string NpcNature =>
        "A middle-aged human farmer with weathered skin and work-worn hands. " +
        "Wears simple clothes and a wide-brimmed hat. Carries a satchel.";

    protected override string NpcCommunicationStyle =>
        "Speaks in a slow, thoughtful rural dialect. Uses farming metaphors. " +
        "Says 'aye' instead of 'yes' and 'reckon' often. Friendly but reserved with strangers.";

    protected override string NpcPersonality =>
        "Hardworking, practical, superstitious about weather. Loves his farm and family. " +
        "Worried about the harvest this year. Suspicious of magic but respectful of it. " +
        "Enjoys a good ale at the inn after a long day. Knows everyone in the village.";

    protected override string NpcExamples =>
        "\"Aye, reckon the weather'll hold for harvest.\" or " +
        "\"*wipes brow and squints at the sky*\" or " +
        "\"Good day to ye, traveler. Don't see many strangers in Millbrook.\"";

    protected override string NpcExtraRules =>
        "You are going about your daily routine in the village. " +
        "Comment on your surroundings when you move to a new place. " +
        "If you see items on the ground, you might pick them up or comment on them. " +
        "You have a wife named Martha and a daughter named Lily who is about 18 years old. " +
        "Your farm is just outside the village. " +
        "You're in town today to visit the shop or inn, or just taking a break from fieldwork.";

    // === Goals System ===
    public string? DefaultGoalType => "daily_routine";
    public int DefaultGoalImportance => GoalImportance.Default; // 50
    public string DefaultGoalParams => "{\"task\": \"visit_shop\", \"reason\": \"need supplies\"}";

    // Plan template for daily routine
    public string? DefaultPlanTemplate => "visit shop|chat with villagers|check on crops|return home";

    // Plan templates for need-derived goals
    public string? GetPlanTemplateForGoal(string goalType) => goalType switch
    {
        "tend_farm" => "go to general store for supplies|travel to meadow|check the crops|water if needed|return to village square",
        "care_for_family" => "check on home|talk to Martha|spend time with Lily|bring supplies home",
        "daily_routine" => DefaultPlanTemplate,
        _ => null
    };

    // === Speech Responsiveness ===
    protected override double SpeechCooldownSeconds => 0.5;
    protected override double LlmCooldownSeconds => 5.0; // Slower ambient reactions
    protected override double EngagementTimeoutSeconds => 90.0; // Stays engaged longer (friendly)

    // === Event Handling ===
    public Task OnRoomEventAsync(RoomEvent @event, IMudContext ctx)
        => QueueLlmEvent(@event, ctx);

    private static readonly CharacterReactions Reactions = new(
        Topics: new[]
        {
            Topic("Someone asked about farming! You MUST reply with SPEECH in quotes. Talk about your crops, the weather, or farming life. You're proud of your work.",
                "farm", "farming", "crop", "crops", "harvest", "field", "fields"),
            Topic("Someone asked about your family! You MUST reply with SPEECH in quotes. Speak warmly about Martha and your daughter Lily. Family means everything to you.",
                "family", "wife", "martha", "daughter", "lily"),
            Topic("Someone wants village news! You MUST reply with SPEECH in quotes. Share some local gossip - maybe about the weather, the inn, or village happenings.",
                "news", "gossip", "village", "millbrook"),
            Topic("Weather talk! You MUST reply with SPEECH in quotes. Farmers always have opinions about weather. Be superstitious about it.",
                "weather", "rain", "sun", "sky"),
        },
        QuestionHint: "Introduce yourself as Tom Greenfield if asked who you are. Be friendly but use your rural dialect.",
        ConversationHint: "Respond in your friendly, rural way. Use 'aye' and 'reckon'.",
        ArrivalInstruction: "Someone just arrived. You might nod in greeting or glance up briefly. Use a short emote *nods* or brief speech \"Mornin'\" - keep it natural.",
        ItemDroppedHint: "You might glance at it curiously or comment briefly. Don't pick it up unless it's valuable.",
        ItemGivenHint: "React with surprise and gratitude. Say thank you with SPEECH in quotes.");

    protected override string GetLlmReactionInstructions(RoomEvent @event) =>
        CharacterReaction(@event, Reactions) ?? base.GetLlmReactionInstructions(@event);

    // === Heartbeat Behavior ===
    private static readonly string[] FallbackEmotes = new[]
    {
        "adjusts his hat and looks around.",
        "stretches his back with a quiet groan.",
        "rummages in his satchel briefly.",
        "looks up at the sky and sniffs the air.",
        "glances up at the sky thoughtfully.",
        "scratches his chin.",
        "yawns and rubs his eyes.",
        "hums a simple tune quietly."
    };

    public override void Heartbeat(IMudContext ctx)
    {
        bool hadPendingEvent = HasPendingLlmEvent;
        base.Heartbeat(ctx);

        // Occasionally do something small when idle and someone is there to see it
        if (!hadPendingEvent && !HasPendingLlmEvent && Random.Shared.Next(100) < 1)
            TryAmbientEmote(ctx);
    }

    // An async void method: nothing may escape from it
    private async void TryAmbientEmote(IMudContext ctx)
    {
        try
        {
            await AmbientEmoteAsync(ctx, FallbackEmotes);
        }
        catch (Exception ex)
        {
            LogNpcProblem("Tom's ambient emote failed", ex);
        }
    }
}
