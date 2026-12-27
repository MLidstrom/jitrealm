using System;
using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>A lean grey wolf of Whisperwood.</summary>
public sealed class Wolf : MonsterBase, IAdventureOnly
{
    public override string Name => "wolf";
    public override IReadOnlyList<string> Aliases => new[] { "wolf", "grey wolf" };

    protected override string GetDefaultDescription() =>
        "A lean grey wolf with burrs in its coat and eyes the colour of old amber. " +
        "It watches you without blinking.";

    public override int MaxHP => 30;
    public override int ExperienceValue => 40;
    public override int AggroDelaySeconds => 4;
    public override int RespawnDelaySeconds => 90;
    public override (int min, int max) WeaponDamage => (2, 5);
    public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(2);

    public override IReadOnlyList<(string Blueprint, int Chance)> Loot => new[] { ("Items/wolf_pelt.cs", 70) };
    protected override string DeathCry => "yelps and falls still.";
    protected override string ReturnMessage => "pads out from between the trees.";
}
