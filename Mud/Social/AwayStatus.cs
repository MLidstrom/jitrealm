namespace JitRealm.Mud.Social;

/// <summary>
/// A player who has stepped away from the keyboard (<c>afk</c>). It is kept in the player's own state
/// and ends as soon as they type anything else, or when they log in. Others see it in <c>who</c>, in the
/// room listing, and when they tell or whisper to the one who is away.
/// </summary>
public static class AwayStatus
{
    public const string TextKey = "afk";
    public const string SinceKey = "afk_since";
    public const string AutoKey = "afk_auto";
    public const int MaxLength = 80;

    public static bool IsAway(IReadOnlyStateStore state) => state.Has(SinceKey);

    /// <summary>What the player said they were doing, or null.</summary>
    public static string? TextOf(IReadOnlyStateStore state) => state.Get<string>(TextKey);

    /// <summary>True when the absence was marked by the server for lack of input, not by <c>afk</c>.</summary>
    public static bool IsAutomatic(IReadOnlyStateStore state) => state.Has(SinceKey) && state.Has(AutoKey);

    /// <summary>
    /// Marks a player away for lack of input. <paramref name="since"/> is their last input, so that
    /// <c>who</c> shows how long they have really been gone.
    /// </summary>
    public static void SetAutomatic(IStateStore state, DateTimeOffset since)
    {
        Set(state, null, since);
        state.Set(AutoKey, true);
    }

    public static void Set(IStateStore state, string? text, DateTimeOffset now)
    {
        state.Remove(AutoKey);
        state.Set(SinceKey, now.UtcTicks);
        if (text is null) state.Remove(TextKey);
        else state.Set(TextKey, text);
    }

    /// <summary>Ends the absence. False when the player was not away.</summary>
    public static bool Clear(IStateStore state)
    {
        if (!state.Has(SinceKey)) return false;
        state.Remove(SinceKey);
        state.Remove(TextKey);
        state.Remove(AutoKey);
        return true;
    }

    /// <summary>"away", "away 12 min" or "away 1 h 5 min", with what they are doing after a colon.</summary>
    public static string Describe(IReadOnlyStateStore state, DateTimeOffset now)
    {
        var minutes = state.Has(SinceKey)
            ? (int)Math.Max(0, (now.UtcTicks - state.Get<long>(SinceKey)) / TimeSpan.TicksPerMinute)
            : 0;
        var how = minutes switch
        {
            0 => "away",
            < 60 => $"away {minutes} min",
            _ => minutes % 60 == 0 ? $"away {minutes / 60} h" : $"away {minutes / 60} h {minutes % 60} min"
        };
        if (IsAutomatic(state)) how += " (idle)";
        return TextOf(state) is { Length: > 0 } text ? $"{how}: {text}" : how;
    }

    /// <summary>
    /// The line the sender of a tell or whisper gets when the one told is away ("Alice is away: eating."),
    /// or null. Someone who is ignored by the one told gets nothing, so that being away does not give away
    /// what the ignore list keeps quiet.
    /// </summary>
    public static string? NoticeFor(WorldState state, string targetId, string senderId)
    {
        if (state.Objects?.Get<IPlayer>(targetId) is not { } target) return null;
        var targetState = state.CreateContext(targetId).State;
        if (!IsAway(targetState) || IgnoreList.Blocks(state, targetId, senderId)) return null;

        var name = Names.For(target, NameStyle.Definite);
        return TextOf(targetState) is { Length: > 0 } text ? $"{name} is away: {text}." : $"{name} is away.";
    }
}
