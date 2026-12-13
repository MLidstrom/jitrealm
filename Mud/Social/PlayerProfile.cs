namespace JitRealm.Mud.Social;

/// <summary>
/// What a player writes about themselves: a description shown when others look at them,
/// a title and a longer bio. Kept in the player's own state, so it is saved with the player.
/// </summary>
public static class PlayerProfile
{
    public const string DescriptionKey = "profile_desc";
    public const string TitleKey = "profile_title";
    public const string BioKey = "profile_bio";

    public const int MaxDescription = 500;
    public const int MaxTitle = 40;
    public const int MaxBio = 1000;

    /// <summary>
    /// One line of plain text: control characters (including terminal escape codes) are dropped and
    /// white space is collapsed. Null when nothing is left.
    /// </summary>
    public static string? Clean(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var chars = text.Where(c => !char.IsControl(c) || char.IsWhiteSpace(c)).ToArray();
        var cleaned = string.Join(' ', new string(chars).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (cleaned.Length == 0) return null;

        return cleaned.Length <= maxLength ? cleaned : cleaned[..maxLength].TrimEnd();
    }

    public static string? Get(IReadOnlyStateStore state, string key) => state.Get<string>(key);

    public static void Set(IStateStore state, string key, string? value)
    {
        if (value is null) state.Remove(key);
        else state.Set(key, value);
    }
}
