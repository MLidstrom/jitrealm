using System;
using System.Collections.Generic;
using System.Linq;
using JitRealm.Mud;

// What the adventuring parts of the world share: the contracts between monsters, players,
// weapons and the rumour mill, and the tables of bounties and spells.

/// <summary>A monster: something that can be hunted, and may hunt you.</summary>
public interface IFoe : IHasExperienceValue
{
    bool IsAggressive { get; }
}

/// <summary>A player who takes bounties and casts spells.</summary>
public interface IAdventurer : IPlayer
{
    /// <summary>Count a kill towards the bounties this player has taken.</summary>
    void RecordKill(string kind);
}

/// <summary>A weapon that remembers what it has killed, and earns a name.</summary>
public interface IRemembersKills : IWeapon
{
    /// <summary>Extra damage the weapon has earned.</summary>
    int Bonus { get; }

    /// <summary>Remember a kill. Returns a line for the wielder when the weapon changes.</summary>
    string? RecordKill(string kind);
}

/// <summary>Deeds that people talk about. The stories grow each time they are told.</summary>
public interface IRumourDaemon : IDaemon
{
    /// <summary>Something happened. kind is "slew", "died" or "quest".</summary>
    void Record(string who, string kind, string subject);

    /// <summary>Tell one story, which makes it a little bigger. Null when nothing has happened.</summary>
    string? Tell();

    /// <summary>The latest stories as they sound now, without retelling them.</summary>
    IReadOnlyList<string> Heard(int max);
}

/// <summary>
/// A bounty: kill a number of one kind of monster. It is taken at the notice board in the village square,
/// unless <paramref name="Place"/> (a room path) and <paramref name="Where"/> (how to say it) name another
/// giver, whose name is <paramref name="From"/>.
/// </summary>
public sealed record Bounty(string Id, string Title, string Target, int Count, int Experience, int Copper, string Pitch,
    string Place = "Rooms/village_square.cs", string Where = "the notice board in the village square", string From = "the board")
{
    public bool OnTheBoard => Place == "Rooms/village_square.cs";
}

public static class Bounties
{
    public static readonly IReadOnlyList<Bounty> All = new[]
    {
        new Bounty("goblin", "Shinies in the Meadow", "goblin", 1, 60, 300,
            "Something small and green has been taking spoons. Deal with it. Look north, in the meadow."),
        new Bounty("wolves", "Howls in Whisperwood", "wolf", 3, 150, 800,
            "Three wolves fewer and the shepherds may sleep. Whisperwood lies north of the meadow."),
        new Bounty("wight", "The Barrow King", "barrow wight", 1, 400, 20000,
            "Something walks the old barrow at night. The reward is generous. So is the risk."),
        new Bounty("gnawer", "The Thing Below the Hollow", "hollow gnawer", 1, 120, 600,
            "The gnawer in the den north of the shrine must die before it reaches the reliquary. Do it, and the hollow will thank you.",
            Place: "Rooms/keeper_hut.cs", Where: "Maren, the keeper in the hollow's hut (north of the Hollow Gate, east of the meadow)", From: "Maren"),
    };

    public static Bounty? Find(string id) =>
        All.FirstOrDefault(b => b.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}

public enum SpellEffect { Harm, Heal }

/// <summary>A spell drawn from the sky: the time of day and the weather change its strength.</summary>
public sealed record Spell(string Name, SpellEffect Effect, int Cost, int Min, int Max, string Sky);

public static class SkyMagic
{
    public static readonly IReadOnlyList<Spell> Spells = new[]
    {
        new Spell("spark", SpellEffect.Harm, 8, 7, 11, "feeds on rain, and doubles in a thunderstorm"),
        new Spell("moonfire", SpellEffect.Harm, 10, 9, 13, "burns bright at night and pale by day"),
        new Spell("mend", SpellEffect.Heal, 8, 20, 28, "is strongest under the sun"),
    };

    public static Spell? Find(string name) =>
        Spells.FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// How strong a spell is right now (1.0 is normal). Under a roof the sky cannot help,
    /// and everything is weaker.
    /// </summary>
    public static double Strength(string spell, bool outdoors, bool isDay, bool isNight, bool isRaining, bool isStorm)
    {
        if (!outdoors)
            return 0.75;

        return spell switch
        {
            "spark" => isStorm ? 2.0 : isRaining ? 1.5 : 1.0,
            "moonfire" => isNight ? 1.75 : isDay ? 0.6 : 1.0,
            "mend" => isDay ? 1.5 : 1.0,
            _ => 1.0
        };
    }
}
