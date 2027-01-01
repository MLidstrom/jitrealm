using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>
/// Barnaby Thimblewick - a friendly shopkeeper who greets visitors.
/// Stock is stored in the shop_storage room; a sign in the shop lists prices.
/// </summary>
public sealed class Shopkeeper : NPCBase, ILlmNpc, IHasDefaultGoal, IHasDefaultNeeds, IHasAppearance, IHasOutfit
{
    public string Appearance => "man_stout;skin=fair;face=3;hair=balding/grey;beard=mustache;glasses=round_glasses;top=shirt/blue;bottom=trousers/grey;feet=boots/leather";
    public IReadOnlyList<(string Blueprint, string Colour)> Outfit => new[] { ("Items/apron.cs", "leather") };

    // What drives this character; the driver keeps the database in line with these
    public string? DefaultGoalType => "sell_items";
    public IReadOnlyList<(string NeedType, int Level)> DefaultNeeds => new[]
    {
        ("maintain_shop", NeedLevel.Primary),
        ("make_profit", NeedLevel.Secondary)
    };

    public override string Name => "shopkeeper";
    public override string? ProperName => "Barnaby";
    protected override string GetDefaultDescription() =>
        "A stout, balding man in his late fifties with rosy cheeks and twinkling blue eyes behind " +
        "small round spectacles. His leather apron is well-worn but clean, and his thick fingers " +
        "are surprisingly nimble from years of counting coins and wrapping packages. A magnificent " +
        "grey mustache, waxed to perfect curls at the tips, gives him a distinguished air despite " +
        "the flour dust perpetually dusting his shoulders. A small brass nameplate on his apron " +
        "reads 'Barnaby Thimblewick'.";
    public override int MaxHP => 500;

    public override IReadOnlyList<string> Aliases => new[]
    {
        "shopkeeper", "barnaby", "thimblewick", "barnaby thimblewick",
        "keeper", "merchant", "shop keeper", "store keeper"
    };

    // === LLM configuration: Barnaby talks and emotes and stays behind his counter ===
    public NpcCapabilities Capabilities =>
        NpcCapabilities.CanSpeak |
        NpcCapabilities.CanEmote |
        NpcCapabilities.CanManipulateItems;

    public string SystemPrompt => BuildSystemPrompt();

    public Task OnRoomEventAsync(RoomEvent @event, IMudContext ctx)
        => QueueLlmEvent(@event, ctx);

    protected override string NpcIdentity => "Barnaby Thimblewick, the keeper of the General Store in Millbrook";

    protected override string NpcNature =>
        "A stout, balding man in his late fifties with rosy cheeks, round spectacles and a magnificent waxed grey mustache. " +
        "He wears a well-worn leather apron.";

    protected override string NpcCommunicationStyle =>
        "Cheerful, courteous and a little long-winded, with 'my dear friend' and 'splendid' never far away. " +
        "Two or three sentences at most.";

    protected override string NpcPersonality =>
        "Loves his shop, a neat ledger and old coins, which he collects. Honest in trade, proud of his mustache, " +
        "and always ready to hear the news of the village.";

    protected override string NpcExamples =>
        "\"Splendid choice, my dear friend! That one came in only last week.\" or " +
        "\"*polishes his spectacles on his apron*\" or " +
        "\"An old coin, you say? I should very much like to see it.\"";

    protected override string NpcExtraRules =>
        "You never leave your shop. You do not fight. " +
        "You only know what a shopkeeper in the village of Millbrook would know. " +
        "Customers buy and sell at the counter themselves (buy <item>, sell <item>): never say that a sale is done, " +
        "never give goods away and never agree on another price. " +
        "You sell what your sign lists and nothing else; do not invent goods or prices. " +
        $"Your sign reads:\n{WrittenInRoom()}";

    // Little to decide: think about the goal now and then rather than every ten seconds
    protected override double GoalThinkIntervalSeconds => 120.0;

    public string DefaultPlanTemplate => "tidy the shelves|look over the ledger|dust the jars|wait for a customer";

    public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(4);

    public override void OnLoad(IMudContext ctx)
    {
        base.OnLoad(ctx);
        ctx.State.Set("name", "Barnaby");
    }

    public override string? GetGreeting(IPlayer player) =>
        "Ah, welcome, welcome! I'm Barnaby Thimblewick. Browse my wares if you wish, friend!";

    private static readonly string[] IdleActions = new[]
    {
        "polishes a dusty bottle with his apron.",
        "counts some coins, muttering softly.",
        "adjusts his spectacles and peers at a shelf.",
        "strokes his magnificent mustache thoughtfully.",
        "hums a cheerful tune while organizing wares.",
        "examines an old coin from his collection."
    };

    public override void Heartbeat(IMudContext ctx)
    {
        base.Heartbeat(ctx);

        IdleEmote(ctx, 0.05, IdleActions);
    }
}
