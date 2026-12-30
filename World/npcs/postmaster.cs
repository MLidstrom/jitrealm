using System;
using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.Mud.AI;

/// <summary>
/// Cornelius Inksworth - a fussy, bureaucratic postmaster.
/// Thin, stooped, with ink-stained fingers and wire-rimmed spectacles.
/// </summary>
public sealed class Postmaster : NPCBase, IHasDefaultGoal, IHasDefaultNeeds, IHasAppearance, IHasOutfit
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
