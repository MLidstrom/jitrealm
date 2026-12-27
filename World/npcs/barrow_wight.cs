using System;
using System.Collections.Generic;
using JitRealm.Mud;

/// <summary>
/// The wight of the old barrow. It sleeps by day: it only attacks at night, or once hurt.
/// </summary>
public sealed class BarrowWight : MonsterBase, IAdventureOnly
{
    public override string Name => "barrow wight";
    public override IReadOnlyList<string> Aliases => new[] { "barrow wight", "wight", "king" };

    private bool Awake => HP < MaxHP || (Ctx?.World.GetDaemon<ITimeDaemon>("TIME_D")?.IsNight ?? false);

    protected override string GetDefaultDescription() => Awake
        ? "A tall, withered king in green-black mail. Cold light burns where his eyes should be."
        : "A tall, withered king sits motionless on a stone seat, a blade across his knees. He seems to sleep.";

    public override bool IsAggressive => Awake;
    public override int MaxHP => 90;
    public override int ExperienceValue => 200;
    public override int AggroDelaySeconds => 3;
    public override int RespawnDelaySeconds => 600;
    public override int TotalArmorClass => 2;
    public override (int min, int max) WeaponDamage => (5, 10);
    public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(2);
    protected override int RegenAmount => 1;

    public override int LootCopper => 10000;
    public override IReadOnlyList<(string Blueprint, int Chance)> Loot => new[] { ("Items/barrow_blade.cs", 100) };
    protected override string DeathCry => "sighs like a closing tomb and crumbles to dust.";
    protected override string ReturnMessage => "gathers himself out of the dust and sits down again.";
}
