namespace JitRealm.Mud.AI;

/// <summary>What people call their kin, for each role in <see cref="IHasRelations"/> (the role is what the one called is).</summary>
public static class Relatives
{
    private static readonly Dictionary<string, string[]> Terms = new(StringComparer.OrdinalIgnoreCase)
    {
        ["father"] = ["father", "dad", "daddy", "papa", "pa"],
        ["mother"] = ["mother", "mom", "mum", "mama", "ma"],
        ["daughter"] = ["daughter", "my girl"],
        ["son"] = ["son", "my boy"],
        ["husband"] = ["husband"],
        ["wife"] = ["wife"],
        ["brother"] = ["brother", "bro"],
        ["sister"] = ["sister", "sis"]
    };

    /// <summary>The words for a role; none for one that is not known.</summary>
    public static string[] WordsFor(string role) => Terms.GetValueOrDefault(role) ?? [];
}
