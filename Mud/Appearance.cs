namespace JitRealm.Mud;

/// <summary>The line that says how a person looks: the body first, then <c>key=value</c>, with semicolons between.</summary>
public static class Appearance
{
    /// <summary>The key in the state of a player.</summary>
    public const string StateKey = "appearance";

    /// <summary>
    /// The value of each key, taken from <paramref name="fallback"/> where the line has none that is allowed,
    /// and what in the line was not understood.
    /// </summary>
    public static (IReadOnlyDictionary<string, string> Person, IReadOnlyList<string> Faults) Read(
        string? line, IReadOnlyDictionary<string, string>? fallback, LookCatalog catalog)
    {
        var person = fallback is null ? new Dictionary<string, string>() : new Dictionary<string, string>(fallback);
        var faults = new List<string>();
        var pieces = (line ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < pieces.Length; i++)
        {
            var at = pieces[i].IndexOf('=');
            var (key, value) = i == 0 && at < 0 ? ("body", pieces[i]) : at < 0 ? ("", "") : (pieces[i][..at], pieces[i][(at + 1)..]);
            if (catalog.Allows(key, value))
                person[key] = value;
            else
                faults.Add(pieces[i]);
        }

        return (person, faults);
    }

    /// <summary>The line of a person who has every key, and what is worn in the other places.</summary>
    public static string Write(IReadOnlyDictionary<string, string> person) =>
        string.Join(';', LookCatalog.Keys.Concat(LookCatalog.ItemKeys.Where(person.ContainsKey)).Select(key => key == "body" ? person[key] : $"{key}={person[key]}"));
}
