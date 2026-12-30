using System;
using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>
/// Barnaby Thimblewick - a friendly shopkeeper who greets visitors.
/// Stock is stored in the shop_storage room; a sign in the shop lists prices.
/// </summary>
public sealed class Shopkeeper : NPCBase, IHasDefaultGoal, IHasDefaultNeeds, IHasAppearance, IHasOutfit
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
