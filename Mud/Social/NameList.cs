namespace JitRealm.Mud.Social;

/// <summary>A list of player names kept in lower case in a player's own state, under a key.</summary>
public static class NameList
{
    public const int MaxEntries = 100;

    public static IReadOnlyList<string> Get(IReadOnlyStateStore state, string key) =>
        state.Get<List<string>>(key) ?? new List<string>();

    public static bool Add(IStateStore state, string key, string name)
    {
        var list = Get(state, key).ToList();
        var lower = name.ToLowerInvariant();
        if (list.Contains(lower) || list.Count >= MaxEntries) return false;
        list.Add(lower);
        state.Set(key, list);
        return true;
    }

    public static bool Remove(IStateStore state, string key, string name)
    {
        var list = Get(state, key).ToList();
        if (list.RemoveAll(n => n == name.ToLowerInvariant()) == 0) return false;
        if (list.Count == 0) state.Remove(key);
        else state.Set(key, list);
        return true;
    }

    /// <summary>A name a player could have: 3-20 letters and digits.</summary>
    public static bool IsValidName(string name) =>
        name.Length is >= 3 and <= 20 && name.All(char.IsLetterOrDigit);
}
