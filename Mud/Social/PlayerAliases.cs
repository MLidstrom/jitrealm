using JitRealm.Mud.Commands;

namespace JitRealm.Mud.Social;

public enum AliasResult
{
    Ok,
    BadName,
    IsCommand,
    BadText,
    TooMany
}

/// <summary>
/// A player's own short words for what they type often ("gac" for "get all from corpse"), kept in the
/// player's state. An alias is one command, expanded once before the line is read: it cannot call
/// another alias, and it can never take over a word that is already a command.
/// </summary>
public static class PlayerAliases
{
    public const string Key = "aliases";
    public const int MaxCount = 30;
    public const int MaxNameLength = 12;
    public const int MaxTextLength = 200;

    /// <summary>The longest line an alias may expand to, with what was typed after it.</summary>
    public const int MaxLineLength = 500;

    // These are dialogs or leave the game, or undo an alias; an alias does not run them
    private static readonly HashSet<string> NeverRun = new(StringComparer.OrdinalIgnoreCase)
    {
        "alias", "unalias", "password", "sshkey", "quit", "exit", "q"
    };

    public static IReadOnlyDictionary<string, string> Get(IReadOnlyStateStore state) =>
        state.Get<Dictionary<string, string>>(Key) ?? new Dictionary<string, string>();

    /// <summary>A name an alias could have: 1-12 letters and digits.</summary>
    public static bool IsValidName(string name) =>
        name.Length is >= 1 and <= MaxNameLength && name.All(char.IsLetterOrDigit);

    public static AliasResult Set(IStateStore state, CommandRegistry registry, string name, string text, out string cleaned)
    {
        cleaned = PlayerProfile.Clean(text, int.MaxValue) ?? "";
        var key = name.ToLowerInvariant();

        if (!IsValidName(key)) return AliasResult.BadName;
        if (NeverRun.Contains(key) || registry.IsKnown(key)) return AliasResult.IsCommand;

        var firstWord = cleaned.Split(' ', 2)[0];
        if (cleaned.Length == 0 || cleaned.Length > MaxTextLength || NeverRun.Contains(firstWord))
            return AliasResult.BadText;

        var all = Get(state).ToDictionary(p => p.Key, p => p.Value);
        if (!all.ContainsKey(key) && all.Count >= MaxCount) return AliasResult.TooMany;

        all[key] = cleaned;
        state.Set(Key, all);
        return AliasResult.Ok;
    }

    public static bool Remove(IStateStore state, string name)
    {
        var all = Get(state).ToDictionary(p => p.Key, p => p.Value);
        if (!all.Remove(name.ToLowerInvariant())) return false;

        if (all.Count == 0) state.Remove(Key);
        else state.Set(Key, all);
        return true;
    }

    /// <summary>
    /// The line with its first word replaced by the alias, if it is one. What was typed after the word comes
    /// last, or where <c>$*</c> stands in the alias. A word that is a command is left alone, and so is a line
    /// that would grow past <see cref="MaxLineLength"/>.
    /// </summary>
    public static string Expand(string line, IReadOnlyStateStore state, CommandRegistry registry)
    {
        var trimmed = line.Trim();
        var space = trimmed.IndexOf(' ');
        var word = space < 0 ? trimmed : trimmed[..space];
        if (word.Length == 0 || registry.IsKnown(word)) return line;

        if (!Get(state).TryGetValue(word.ToLowerInvariant(), out var text)) return line;

        var rest = space < 0 ? "" : trimmed[(space + 1)..].Trim();
        var expanded = text.Contains("$*")
            ? text.Replace("$*", rest).Trim()
            : rest.Length == 0 ? text : $"{text} {rest}";

        return expanded.Length is > 0 and <= MaxLineLength ? expanded : line;
    }
}
