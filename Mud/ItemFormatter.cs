namespace JitRealm.Mud;

/// <summary>
/// Utility class for formatting item lists with grouping, pluralization, and articles.
/// </summary>
public static class ItemFormatter
{
    /// <summary>
    /// Format a list of item names with grouping and proper grammar.
    /// Examples: "a rusty sword", "2 rusty swords" (from two "a rusty sword"), "an iron helmet"
    /// </summary>
    public static IEnumerable<string> FormatGrouped(IEnumerable<string> names)
    {
        var grouped = names
            .GroupBy(n => n, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key);

        foreach (var group in grouped)
        {
            var count = group.Count();
            var name = group.Key;

            if (count == 1)
            {
                yield return WithArticle(name);
            }
            else
            {
                yield return $"{count} {Pluralize(Grammar.StripArticle(name))}";
            }
        }
    }

    /// <summary>
    /// Format a list of item names as a single comma-separated string.
    /// </summary>
    public static string FormatGroupedList(IEnumerable<string> names)
    {
        var items = FormatGrouped(names).ToList();
        return items.Count > 0 ? string.Join(", ", items) : "";
    }

    /// <summary>
    /// Add an indefinite article (a/an) to a name, unless it already has one.
    /// Kept for existing callers; the logic is in <see cref="Grammar.Indefinite"/>.
    /// </summary>
    public static string WithArticle(string name) => Grammar.Indefinite(name);

    /// <summary>
    /// Pluralize a noun using basic English rules.
    /// Kept for existing callers (world code uses it); the logic is in <see cref="Grammar.Pluralize"/>.
    /// </summary>
    public static string Pluralize(string word) => Grammar.Pluralize(word);
}
