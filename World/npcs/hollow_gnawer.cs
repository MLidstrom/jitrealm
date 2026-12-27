using System;
using System.Collections.Generic;
using JitRealm.Mud;
public sealed class HollowGnawer : MonsterBase, IAdventureOnly
{
public override string Name => "hollow gnawer";
public override IReadOnlyList<string> Aliases => new[] { "gnawer", "hollow gnawer", "gnaw" };
protected override string GetDefaultDescription() =>
"A hairless pallid thing the size of a large dog, all corded muscle and blunt yellow teeth. " +
"Its milky eyes are blind, yet it turns its head unerringly toward the sound of your breath, " +
"and the loose earth of the den shifts where its claws have been busy.";
public override int MaxHP => 45;
public override int ExperienceValue => 60;
public override int AggroDelaySeconds => 5;
public override int RespawnDelaySeconds => 120;
public override (int min, int max) WeaponDamage => (3, 7);
public override TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(2);
public override IReadOnlyList<(string Blueprint, int Chance)> Loot =>
new[] { ("Items/gnawer_fang.cs", 100) };
protected override string DeathCry => "squeals once, curls in on itself, and is still.";
protected override string ReturnMessage => "burrows up out of the loose earth, sniffing.";
}
