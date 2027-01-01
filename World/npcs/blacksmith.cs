using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>
/// Greta Ironhand - a powerfully built master blacksmith.
/// Gruff, no-nonsense, takes immense pride in her craft.
/// </summary>
public sealed class BlacksmithNpc : NPCBase, ILlmNpc, IHasDefaultGoal, IHasDefaultNeeds, IHasAppearance, IHasOutfit
{
    public string Appearance => "woman_stout;skin=tan;face=2;hair=cropped/grey;top=rolled_shirt/grey;bottom=trousers/brown;feet=boots/leather";
    public IReadOnlyList<(string Blueprint, string Colour)> Outfit => new[] { ("Items/apron.cs", "leather") };

    // What drives this character; the driver keeps the database in line with these
    public string? DefaultGoalType => "forge_items";
    public IReadOnlyList<(string NeedType, int Level)> DefaultNeeds => new[]
    {
        ("work_forge", NeedLevel.Primary),
        ("craft_quality", NeedLevel.Secondary)
    };

    public override string Name => "blacksmith";
    public override string? ProperName => "Greta";
    protected override string GetDefaultDescription() =>
        "A powerfully built woman in her forties with arms like tree trunks and hands " +
        "calloused from decades at the forge. Her short-cropped grey hair is singed at the tips, " +
        "and soot permanently darkens the creases around her keen brown eyes. A leather apron " +
        "covers her simple work clothes, and she moves with the confident economy of a master craftsman.";
    public override int MaxHP => 600;

    public override IReadOnlyList<string> Aliases => new[]
    {
        "blacksmith", "greta", "ironhand", "greta ironhand",
        "smith", "smithy"
    };

    // === LLM configuration: Greta talks and emotes and stays at her forge ===
    public NpcCapabilities Capabilities =>
        NpcCapabilities.CanSpeak |
        NpcCapabilities.CanEmote |
        NpcCapabilities.CanManipulateItems;

    public string SystemPrompt => BuildSystemPrompt();

    public Task OnRoomEventAsync(RoomEvent @event, IMudContext ctx)
        => QueueLlmEvent(@event, ctx);

    protected override string NpcIdentity => "Greta Ironhand, the master blacksmith of Millbrook";

    protected override string NpcNature =>
        "A powerfully built woman in her forties with arms like tree trunks, calloused hands and short-cropped grey hair " +
        "singed at the tips. Soot darkens the creases around her keen brown eyes.";

    protected override string NpcCommunicationStyle =>
        "Gruff and to the point. One or two short sentences, no flattery. Warms up when the talk turns to steel and good work.";

    protected override string NpcPersonality =>
        "Takes immense pride in her craft and cannot stand shoddy work or idle boasting. Her kindness shows in what she does, " +
        "not in what she says. Respects anyone who works with their hands.";

    protected override string NpcExamples =>
        "\"Mind the coals. What do you want?\" or " +
        "\"*runs her thumb along an edge and grunts*\" or " +
        "\"Good steel takes its time. So do I.\"";

    protected override string NpcExtraRules =>
        "You never leave your smithy. You do not fight. " +
        "You only know what a blacksmith in the village of Millbrook would know. " +
        "Customers buy and sell at the smithy themselves (buy <item>, sell <item>): never say that a sale is done, " +
        "never give goods away and do not name or invent prices. " +
        "You take no orders and promise no repairs: your hands are full as it is. " +
        StockRule();

    // She knows what is in her own stockroom, so that she does not offer what is not there
    private string StockRule()
    {
        var goods = new SortedSet<string>();
        if (Ctx is not null)
        {
            foreach (var roomId in Ctx.World.ListObjectIds())
            {
                if (!roomId.StartsWith("Rooms/blacksmith_storage", StringComparison.OrdinalIgnoreCase))
                    continue;
                foreach (var id in Ctx.World.GetRoomContents(roomId))
                {
                    if (Ctx.World.GetObject<IItem>(id) is { } item)
                        goods.Add(item.ShortDescription);
                }
            }
        }

        return goods.Count == 0
            ? "You have nothing finished for sale at the moment, and say so if asked."
            : $"What you have for sale, and nothing else: {string.Join(", ", goods)}.";
    }

    // Little to decide: think about the goal now and then rather than every ten seconds
    protected override double GoalThinkIntervalSeconds => 120.0;

    public string DefaultPlanTemplate => "pump the bellows|hammer the iron|quench the piece|inspect the work";

    public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(4);

    public override void OnLoad(IMudContext ctx)
    {
        base.OnLoad(ctx);
        ctx.State.Set("name", "Greta");
    }

    public override string? GetGreeting(IPlayer player) =>
        "*looks up from the anvil* Need something forged? Or buying?";

    private static readonly string[] IdleActions = new[]
    {
        "hammers a glowing piece of metal into shape.",
        "examines a blade, running her thumb along the edge.",
        "pumps the bellows, making the coals flare brighter.",
        "wipes soot from her face with a leather-gloved hand.",
        "inspects a finished piece with a critical eye.",
        "dunks a hot blade into the quenching barrel with a hiss.",
        "tests the weight of a newly forged sword."
    };

    public override void Heartbeat(IMudContext ctx)
    {
        base.Heartbeat(ctx);

        IdleEmote(ctx, 0.05, IdleActions);
    }
}
