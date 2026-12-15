using System.Text.RegularExpressions;

namespace JitRealm.Mud;

/// <summary>
/// English grammar for game text: articles, capital letters, lists, possessives, plurals and verbs.
/// The one place with this logic (docs/plan_language_rules_2026-12-15.md); world code may call it too.
/// </summary>
public static class Grammar
{
    /// <summary>
    /// Make the first letter a capital, leaving the rest as it is. Characters in front of the
    /// first letter that only decorate it ( ( [ " ' * ) are skipped, so "(sitting)" becomes "(Sitting)".
    /// </summary>
    public static string Capitalize(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (char.IsLetterOrDigit(c))
                return text[..i] + char.ToUpperInvariant(c) + text[(i + 1)..];
            if (c is not ('(' or '[' or '"' or '\'' or '*' or ' '))
                return text;
        }
        return text;
    }

    /// <summary>
    /// Put "a" or "an" in front, chosen by sound ("an hour", "a unicorn"). Left alone when the text
    /// already starts with an article or a number ("3 gold coins").
    /// </summary>
    public static string Indefinite(string noun)
    {
        if (string.IsNullOrWhiteSpace(noun) || HasArticle(noun) || char.IsDigit(noun.TrimStart()[0]))
            return noun;

        var trimmed = noun.TrimStart();
        return $"{(StartsWithVowelSound(trimmed) ? "an" : "a")} {trimmed}";
    }

    /// <summary>"a young woman" and "young woman" become "the young woman". Numbers and "the ..." stay as they are.</summary>
    public static string Definite(string noun)
    {
        if (string.IsNullOrWhiteSpace(noun)) return noun;

        var trimmed = noun.TrimStart();
        if (trimmed.StartsWith("the ", StringComparison.OrdinalIgnoreCase) || char.IsDigit(trimmed[0]))
            return trimmed;

        return $"the {StripArticle(trimmed)}";
    }

    /// <summary>Remove a leading "a ", "an " or "the " ("a young woman" gives "young woman").</summary>
    public static string StripArticle(string phrase)
    {
        if (string.IsNullOrWhiteSpace(phrase)) return phrase;

        foreach (var article in new[] { "a ", "an ", "the " })
            if (phrase.StartsWith(article, StringComparison.OrdinalIgnoreCase))
                return phrase[article.Length..];
        return phrase;
    }

    /// <summary>Whether the text starts with "a ", "an " or "the ".</summary>
    public static bool HasArticle(string text) =>
        !string.IsNullOrEmpty(text) && StripArticle(text) != text;

    /// <summary>"Tom" gives "Tom's", "Jess" gives "Jess's", "the farmer" gives "the farmer's".</summary>
    public static string Possessive(string name) =>
        string.IsNullOrWhiteSpace(name) ? name : name + "'s";

    /// <summary>"a", "a and b", "a, b and c": comma between, "and" before the last, no Oxford comma.</summary>
    public static string JoinList(IReadOnlyList<string> parts) => parts.Count switch
    {
        0 => "",
        1 => parts[0],
        _ => string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1]
    };

    /// <summary>The noun as it is for one, otherwise its plural.</summary>
    public static string Plural(string noun, int count) => count == 1 ? noun : Pluralize(noun);

    /// <summary>
    /// The verb for a subject: "say" gives "says" for one and "say" for several or for "you".
    /// </summary>
    public static string Verb(string verb, bool plural) => plural ? verb : ThirdPerson(verb);

    /// <summary>"say" gives "says", "go" gives "goes", "carry" gives "carries", "watch" gives "watches".</summary>
    public static string ThirdPerson(string verb)
    {
        if (string.IsNullOrWhiteSpace(verb)) return verb;

        var lower = verb.ToLowerInvariant();
        if (lower == "have") return "has";
        if (lower is "be" or "are") return "is";
        if (lower.EndsWith("s") || lower.EndsWith("x") || lower.EndsWith("z") ||
            lower.EndsWith("ch") || lower.EndsWith("sh") || lower.EndsWith("o"))
            return verb + "es";
        if (lower.EndsWith("y") && lower.Length > 1 && !IsVowel(lower[^2]))
            return verb[..^1] + "ies";
        return verb + "s";
    }

    // "an" before a vowel sound; the exceptions are words that start with a vowel letter but a
    // consonant sound ("unicorn", "one", "user", "European") and silent h ("hour", "honest", "heir").
    private static readonly Regex ConsonantSoundVowelLetter = new(
        @"^(uni[cfloqtvs]|use|usu|usa|uten|util|ute|uto|ubiq|ura|uri|eu|ew|one|once)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SilentH = new(
        @"^(hour|honest|honou?r|heir)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static bool StartsWithVowelSound(string text)
    {
        if (SilentH.IsMatch(text)) return true;
        if (!IsVowel(char.ToLowerInvariant(text[0]))) return false;
        return !ConsonantSoundVowelLetter.IsMatch(text);
    }

    private static bool IsVowel(char c) => "aeiou".Contains(c);

    /// <summary>
    /// The plural of a noun or a short noun phrase by basic English rules: "red potion" gives "red potions",
    /// "young woman" gives "young women", "bottle of milk" gives "bottles of milk".
    /// </summary>
    public static string Pluralize(string phrase)
    {
        if (string.IsNullOrWhiteSpace(phrase))
            return phrase;

        // The head noun is the word before " of ", otherwise the last word
        var of = phrase.IndexOf(" of ", StringComparison.OrdinalIgnoreCase);
        if (of > 0)
            return Pluralize(phrase[..of]) + phrase[of..];

        var space = phrase.LastIndexOf(' ');
        if (space >= 0)
            return phrase[..(space + 1)] + PluralizeWord(phrase[(space + 1)..]);

        return PluralizeWord(phrase);
    }

    private static string PluralizeWord(string word)
    {
        var lower = word.ToLowerInvariant();

        // Handle common irregular plurals
        if (IrregularPlurals.TryGetValue(lower, out var irregular))
            return PreserveCase(word, irregular);

        // Words ending in s, x, z, ch, sh -> add "es"
        if (lower.EndsWith("s") || lower.EndsWith("x") || lower.EndsWith("z") ||
            lower.EndsWith("ch") || lower.EndsWith("sh"))
        {
            return word + "es";
        }

        // Words ending in consonant + y -> change y to ies
        if (lower.EndsWith("y") && lower.Length > 1 && !IsVowel(lower[^2]))
        {
            return word[..^1] + "ies";
        }

        // Words ending in f or fe -> change to ves (common cases)
        if (lower.EndsWith("fe"))
        {
            return word[..^2] + "ves";
        }
        if (lower.EndsWith("f") && !lower.EndsWith("ff") && !lower.EndsWith("roof") && !lower.EndsWith("chief"))
        {
            return word[..^1] + "ves";
        }

        // Words ending in o preceded by consonant -> add "es" (common cases)
        if (lower.EndsWith("o") && lower.Length > 1 && !IsVowel(lower[^2]))
        {
            // Exceptions that just take 's'
            if (!lower.EndsWith("photo") && !lower.EndsWith("piano") && !lower.EndsWith("zero"))
            {
                return word + "es";
            }
        }

        // Default: add "s"
        return word + "s";
    }

    private static string PreserveCase(string original, string replacement)
    {
        if (string.IsNullOrEmpty(original) || string.IsNullOrEmpty(replacement))
            return replacement;

        // If original starts with uppercase, capitalize replacement
        if (char.IsUpper(original[0]))
            return char.ToUpperInvariant(replacement[0]) + replacement[1..];

        return replacement;
    }

    private static readonly Dictionary<string, string> IrregularPlurals = new(StringComparer.OrdinalIgnoreCase)
    {
        ["man"] = "men",
        ["woman"] = "women",
        ["child"] = "children",
        ["tooth"] = "teeth",
        ["foot"] = "feet",
        ["goose"] = "geese",
        ["mouse"] = "mice",
        ["ox"] = "oxen",
        ["fish"] = "fish",
        ["sheep"] = "sheep",
        ["deer"] = "deer",
        ["staff"] = "staves",
        ["knife"] = "knives",
        ["life"] = "lives",
        ["wife"] = "wives",
        ["wolf"] = "wolves",
        ["elf"] = "elves",
        ["dwarf"] = "dwarves",
        ["thief"] = "thieves",
        ["leaf"] = "leaves",
        ["loaf"] = "loaves",
        ["calf"] = "calves",
        ["half"] = "halves",
        ["self"] = "selves",
        ["shelf"] = "shelves"
    };
}
