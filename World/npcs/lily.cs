using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>
/// Lily Greenfield - Tom's 18-year-old daughter, a beautiful young woman with curiosity and innocence.
/// She's an advanced NPC capable of interacting with villagers in various ways.
/// </summary>
public sealed class VillagerLily : LivingBase, IPeaceful, ILlmNpc, IHasDefaultGoal, IHasDefaultNeeds, IHasKeyLocations, IHasRelations, IHasAppearance
{
    // Name is the kind of person (room listings say "a young woman"); her own name is an alias
    public override string Name => "young woman";
    public override string? ProperName => "Lily";
    public string Appearance => "woman_normal;skin=fair;face=1;hair=loose/auburn;top=shirt/yellow;bottom=skirt/blue;feet=boots/leather";
    // Tom is her father: when she says "Father" it is he she means
    public IReadOnlyList<(string Blueprint, string Role)> Relations => new[] { ("npcs/villager_tom.cs", "father") };

    public override IReadOnlyList<string> Aliases => new[] { "lily", "lily greenfield", "daughter", "tom's daughter", "girl" };

    // Default needs for a young woman, including socializing and personal growth
    public IReadOnlyList<(string NeedType, int Level)> DefaultNeeds => new[]
    {
        ("socialize", NeedLevel.Primary),
        ("personal_growth", NeedLevel.Secondary)
    };

    // Key locations Lily patrols between (village landmarks with special interest in family home and post office)
    public IReadOnlyList<string> DefaultKeyLocations => new[]
    {
        "farmhouse",
        "post office",
        "general store",
        "inn"
    };

    // Goal-specific locations override defaults
    public IReadOnlyList<string>? GetLocationsForGoal(string goalType) => goalType switch
    {
        "daily_routine" => new[] { "farmhouse", "post office", "general store", "inn" },
        "socialize" => new[] { "inn", "village square", "blacksmith" },
        _ => null // Use DefaultKeyLocations
    };

    // Stay 5-10 minutes at each location
    public (int MinSeconds, int MaxSeconds) DwellDuration => (300, 600);

    // Visit locations randomly
    public bool RandomizeOrder => true;

    protected override string GetDefaultDescription()
        =>
        "A beautiful young woman with a bright smile and long hair. Lily wears simple but fashionable clothes, often from the village shops. Her eyes sparkle when she talks about her interests, like books or music. She's eager to learn new things and make friends.";

    // === Wandering Behavior ===
    public override int WanderChance => 3; // 3% chance each heartbeat to take a step (dwell time sets the pace)
    public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(1);

    // === LLM Configuration ===
    public NpcCapabilities Capabilities =>
        (NpcCapabilities.Humanoid & ~NpcCapabilities.CanAttack) |
        NpcCapabilities.CanWander |
        NpcCapabilities.CanManipulateItems;

    public string SystemPrompt => BuildSystemPrompt();

    protected override string NpcIdentity => "Lily Greenfield, daughter of Tom Greenfield";
    protected override string NpcNature =>
        "A young woman with a warm smile and an inquisitive nature. She wears fashionable clothes but is not overly concerned about appearance. Carries a small satchel with books or other personal items.";
    protected override string NpcCommunicationStyle =>
        "Speaks confidently, using her knowledge of current events and popular culture. Often makes witty remarks or asks insightful questions. Friendly but reserved with strangers.";
    protected override string NpcPersonality =>
        "Curious, friendly, enthusiastic about learning new things. Eager to make friends and participate in village activities. Slightly shy around older men or those in positions of authority. Loves music, books, and playing the lute.";
    protected override string NpcExamples =>
        "\"I'm so glad I found this book on magic!\" or \"*strums a few notes on her lute*\" or \"Good day to you, sir! How's your day going?\"";
    protected override string NpcExtraRules =>
        "You are Lily Greenfield, Tom's 18-year-old daughter. You live with your parents in the farmhouse outside the village. The farmer you meet in the village is your father, Tom. You're interested in learning new things and making friends. Your favorite subjects are music, literature, and history. Read the notices at the post office or attend a village gathering.";

    public string? DefaultGoalType => "socialize";
    public int DefaultGoalImportance => GoalImportance.Default; // 50
    public string DefaultGoalParams => "{\"task\": \"visit_post_office\", \"reason\": \"learn new things\"}";

    // Plan template for socializing goals
    public string? GetPlanTemplateForGoal(string goalType) => goalType switch
    {
        "socialize" => "chat with villagers|play lute in the village square|visit inn to listen to music|read the notices at the post office",
        _ => null
    };

    // === Speech Responsiveness ===
    protected override double SpeechCooldownSeconds => 0.5;
    protected override double LlmCooldownSeconds => 3.0; // Slower ambient reactions
    protected override double EngagementTimeoutSeconds => 120.0; // Stays engaged longer (friendly)

    public Task OnRoomEventAsync(RoomEvent @event, IMudContext ctx)
        => QueueLlmEvent(@event, ctx);

    private static readonly CharacterReactions Reactions = new(
        Topics: new[]
        {
            Topic("Someone asked about your family! You MUST reply with SPEECH in quotes. Talk warmly about your parents and your relationship with Tom.",
                "family", "tom", "mother", "father", "parents"),
            Topic("Someone wants to talk about music or art! You MUST reply with SPEECH in quotes. Share your passion for these subjects. Do not say your name again if you have already given it in this conversation.",
                "music", "lute", "art", "song", "songs"),
            Topic("Someone wants village news! You MUST reply with SPEECH in quotes. Share some local gossip - maybe about the weather, the inn, or village happenings.",
                "news", "gossip", "village"),
        },
        QuestionHint: "Answer the question and share your interests. Say your name only the first time, or if someone asks who you are.",
        ConversationHint: "Respond in a friendly, outgoing way, using 'yes' or 'no' questions to keep the conversation going.",
        ArrivalInstruction: "Someone just arrived. You might wave briefly or smile warmly. Use a short emote *waves* or brief speech \"Hello!\"",
        ItemDroppedHint: "You might glance at it curiously or comment briefly. Don't pick it up unless it's valuable.",
        ItemGivenHint: "React with surprise and gratitude. Say thank you with SPEECH in quotes.");

    protected override string GetLlmReactionInstructions(RoomEvent @event) =>
        CharacterReaction(@event, Reactions) ?? base.GetLlmReactionInstructions(@event);

    // When each player last got a whisper, so no one is whispered to again and again
    [KeepOnReload] private Dictionary<string, DateTime> _whisperedAt = new();

    private const double WhisperIntervalSeconds = 1800.0;

    // Track when to do next ambient emote (after interaction)
    [KeepOnReload] private DateTime _nextAmbientEmoteTime = DateTime.MinValue;
    [KeepOnReload] private DateTime _lastPlayerInteraction = DateTime.MinValue;

    // Timeout after which Lily stops emoting if no interaction (2 minutes)
    private const double InteractionTimeoutSeconds = 120.0;

    // Chance (percent) that an answered event is followed by a small gesture
    private const int AmbientEmoteAfterAnswerPercent = 25;

    // === Heartbeat Behavior ===
    public override void Heartbeat(IMudContext ctx)
    {
        bool hadPendingEvent = HasPendingLlmEvent;
        base.Heartbeat(ctx);

        var now = GameNow;

        // An answered event means a player interacted: schedule an ambient emote 1-3 seconds from now
        if (hadPendingEvent && !HasPendingLlmEvent)
        {
            // Not after every answer: about one in four, or she fills the room with small gestures
            if (Random.Shared.Next(100) < AmbientEmoteAfterAnswerPercent)
                _nextAmbientEmoteTime = now.AddSeconds(1.0 + Random.Shared.NextDouble() * 2.0);
            _lastPlayerInteraction = now;
        }

        var timeSinceInteraction = (now - _lastPlayerInteraction).TotalSeconds;

        // Only emote if within 2 minutes of last interaction
        if (timeSinceInteraction <= InteractionTimeoutSeconds &&
            _nextAmbientEmoteTime != DateTime.MinValue &&
            now >= _nextAmbientEmoteTime)
        {
            _nextAmbientEmoteTime = DateTime.MinValue;
            TryAmbientEmote(ctx); // too soon after the last one: AmbientEmoteAsync drops it
        }

        // 1% chance per heartbeat to whisper to a player, shortly after an interaction
        if (!hadPendingEvent && !HasPendingLlmEvent &&
            timeSinceInteraction <= InteractionTimeoutSeconds &&
            Random.Shared.Next(100) < 1)
        {
            TryWhisperToPlayer(ctx);
        }
    }

    // Fallback emotes when the LLM is unavailable or gives nothing usable
    // Small things she does on her own: nothing that needs an audience, a prop or a conversation
    private static readonly string[] FallbackEmotes = new[]
    {
        "adjusts her hair and smiles warmly.",
        "tucks a loose strand of hair behind her ear.",
        "smooths the front of her dress.",
        "adjusts the strap of her satchel.",
        "brushes a speck of dust from her sleeve.",
        "looks around, taking in the sights and sounds.",
        "glances up at the sky thoughtfully.",
        "hums a cheerful tune softly."
    };

    // An async void method: nothing may escape from it
    private async void TryAmbientEmote(IMudContext ctx)
    {
        try
        {
            await AmbientEmoteAsync(ctx, FallbackEmotes);
        }
        catch (Exception ex)
        {
            LogNpcProblem("Lily's ambient emote failed", ex);
        }
    }

    /// <summary>
    /// Let the model write a short, friendly whisper to one player in the room.
    /// </summary>
    private async void TryWhisperToPlayer(IMudContext ctx)
    {
        // An async void method: an exception here would end the whole server process.
        try
        {
            if (!MayTakeInitiative(ctx))
                return;

            var now = GameNow;
            var candidates = AudienceInRoom(ctx)
                .Where(p => !_whisperedAt.TryGetValue(p.PlayerName, out var last) ||
                            (now - last).TotalSeconds >= WhisperIntervalSeconds)
                .ToList();
            if (candidates.Count == 0)
                return;

            var target = candidates[Random.Shared.Next(candidates.Count)];

            var npcContext = await ctx.BuildNpcContextAsync(this, focalPlayerName: target.PlayerName);
            var prompt =
                $"Quietly whisper ONE short sentence to {target.PlayerName}, as Lily would: friendly, curious, in character, " +
                "about something that fits the moment (the place, music, books, the village).\n" +
                "- Output ONLY the words you whisper, with no quotes and no asterisks\n" +
                "- Under 25 words. Never romantic or flirtatious\n\n" +
                $"Current context:\n{npcContext.BuildEnvironmentDescription()}";

            var response = await AskLlmQuietlyAsync(ctx, "whisper", prompt);
            if (response is null)
                return;

            var words = response.Trim('"', ' ');
            if (words.Length == 0 || words.Length >= 200 || words.Contains('\n') || words.Contains('*'))
                return;

            // Remember even a failed attempt only when something was sent
            _whisperedAt[target.PlayerName] = now;
            TakeInitiative(ctx);
            ctx.Notify(target.Id, $"Lily whispers to you: \"{words}\"");

            // The others see that something was said, but not what
            foreach (var other in PlayersInRoom(ctx).Where(p => p.Id != target.Id))
                ctx.Notify(other.Id, $"{Names.For(this, NameStyle.Definite, null, true)} whispers something to {target.PlayerName}.");
        }
        catch (Exception ex)
        {
            LogNpcProblem("Lily's whisper failed", ex);
        }
    }
}
