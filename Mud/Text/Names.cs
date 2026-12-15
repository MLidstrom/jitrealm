namespace JitRealm.Mud;

/// <summary>How a thing is introduced: "a goblin" (a list, a first mention) or "the goblin" (running text).</summary>
public enum NameStyle
{
    Indefinite,
    Definite
}

/// <summary>
/// The one way from an object to the words used for it in game text
/// (docs/plan_language_rules_2026-12-15.md, section 5).
/// Players are called by their name. Something with a proper name is called that, for everyone.
/// Everything else gets "a" or "the" in front of its kind. <c>sentenceStart</c> gives it a capital.
/// </summary>
public static class Names
{
    public static string For(IMudObject obj, NameStyle style, IMudObject? viewer = null, bool sentenceStart = false)
    {
        var text = Compose(obj, style);
        return sentenceStart ? Grammar.Capitalize(text) : text;
    }

    /// <summary>
    /// The same by id: a logged-in player is found by session, anything else in the object registry.
    /// An id that is nothing known comes back as it is.
    /// </summary>
    public static string ForId(WorldState state, string id, NameStyle style, string? viewerId = null, bool sentenceStart = false)
    {
        if (state.Sessions.GetByPlayerId(id)?.PlayerName is { } playerName)
            return sentenceStart ? Grammar.Capitalize(playerName) : playerName;

        var obj = state.Objects?.Get<IMudObject>(id);
        return obj is null
            ? (sentenceStart ? Grammar.Capitalize(id) : id)
            : For(obj, style, viewerId is null ? null : state.Objects?.Get<IMudObject>(viewerId), sentenceStart);
    }

    private static string Compose(IMudObject obj, NameStyle style)
    {
        if (obj is IPlayer player)
            return player.PlayerName;

        if (obj is IHasDisplayName display)
        {
            if (!string.IsNullOrWhiteSpace(display.ProperName))
                return display.ProperName;
            return WithArticle(display.BareName, style);
        }

        // Objects that do not say how they want to be named: livings have a ready short form, the rest a name
        return obj is ILiving living
            ? WithArticle(Grammar.StripArticle(living.ShortDescription), style)
            : WithArticle(Grammar.StripArticle(obj.Name), style);
    }

    private static string WithArticle(string bare, NameStyle style) =>
        style == NameStyle.Definite ? Grammar.Definite(bare) : Grammar.Indefinite(bare);
}
