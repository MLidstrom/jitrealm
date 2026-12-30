using System;
using System.Collections.Generic;
using JitRealm.Mud;
using JitRealm.Mud.AI;
/// <summary>
/// Maren the Hollow Keeper - a hermit who guards the old shrine in the hollow.
/// </summary>
public sealed class HollowKeeper : NPCBase, IHasDefaultGoal, IHasDefaultNeeds, IHasAppearance, IHasOutfit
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
public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(4);
public override void OnLoad(IMudContext ctx)
{
base.OnLoad(ctx);
ctx.State.Set("name", "Maren");
}
public override string? GetGreeting(IPlayer player) =>
"You've the look of someone who followed the hollow's pull. Rest a while, traveller. " +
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
