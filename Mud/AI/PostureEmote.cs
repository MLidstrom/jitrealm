using System.Text.RegularExpressions;

namespace JitRealm.Mud.AI;

/// <summary>What a part of an emote says about how its actor sits or stands.</summary>
public enum PosturePart
{
    /// <summary>Nothing.</summary>
    None,
    /// <summary>It sits down: "settles onto a stool", "takes a seat".</summary>
    SitsDown,
    /// <summary>It sits already, or sits down: "leans back in her chair", "sits by the fire".</summary>
    Sits,
    /// <summary>It gets up: "stands up", "rises from the bench".</summary>
    GetsUp
}

/// <summary>
/// Reads an emote for sitting down and getting up, so that the figure does what the words say
/// (<see cref="NpcCommandExecutor.WithPosture"/>). Knows words only, nothing of the room.
/// </summary>
public static class PostureEmote
{
    private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private const string SeatWord = @"(?:rocking chair|armchair|chair|bar ?stool|stool|bench|seat|pew|couch|sofa)";
    // "quietly", but not "nearly": she does not sit then
    private const string Adverbs = @"(?:(?!(?:near|hard|on|bare|scarce)ly\b)\w+ly\s+)*";
    private const string Start = "^" + Adverbs;
    private const string Self = @"(?:(?:her|him|it|them)sel(?:f|ves)\s+)?";
    private const string OnASeat = @"(?:the|an?|her|his|its|their|one of the)\s+(?:[\w'-]+\s+){0,2}?" + SeatWord + @"s?\b";

    private const string GroundWord = @"(?:ground|floorboards|floor|grass|earth|dirt|sand|snow|moss|cobblestones|cobbles|flagstones|rug|carpet)";
    private const string OnTheGround = @"\b(on|onto|upon|to|in)\s+(the|an?|her|his|its|their)\s+((?:[\w'-]+\s+){0,2}?)(" + GroundWord + @")\b";

    private static readonly Regex Separator = new(@"(\s*[,;.]\s+(?:and\s+then\s+|and\s+|then\s+)?|\s+and\s+(?:then\s+)?|\s+then\s+)", Options);

    private static readonly Regex DownPattern = new(
        Start + @"(?:" +
        @"sits\s+(?:back\s+)?down\b" +
        @"|(?:takes|finds|has|claims)\s+(?:an?|the|her|his|its|their)\s+(?:[\w'-]+\s+)?seat\b" +
        @"|pulls\s+(?:up|out)\s+" + OnASeat +
        @"|(?:sits|settles|sinks|drops|plops|flops|slumps|lowers|perches|eases|slides|slips|climbs|hops|collapses|falls)\s+" + Self +
            @"(?:(?:back|down|heavily|\w+ly)\s+)*(?:onto|into|upon)\s+" + OnASeat +
        @"|(?:settles|sinks|drops|plops|flops|slumps|lowers|perches|eases)\s+" + Self +
            @"(?:(?:back|\w+ly)\s+)*down\s+(?:\w+ly\s+)*(?:on|in)\s+" + OnASeat +
        @"|(?:sits|settles|sinks|perches|lowers|plops|flops|slumps)\s+" + Self + @"(?:(?:back|down|\w+ly)\s+)*onto\s" +
        @"|joins\s+\w+\s+on\s+" + OnASeat +
        @")", Options);

    private static readonly Regex SitsPattern = new(
        Start + @"(?:" +
        @"sits(?=$|\s+(?:back|on|upon|in|at|by|beside|near|next|with|there|opposite|across|under|for|still|alone|\w+ly)\b)" +
        @"|(?:settles|sinks|drops|plops|flops|slumps|lowers|perches|eases|rests|leans|shifts|sways|turns|rocks|relaxes|lounges|reclines|stays|remains|fidgets|wriggles|swivels|stretches|scoots)\s+" + Self +
            @"(?:(?:back|forward|around|over|sitting|seated|\w+ly)\s+)*(?:on|in)\s+" + OnASeat +
        @"|(?:sits|settles|sinks|plops|flops|slumps|lowers|eases)\s+" + Self + @"(?:(?:back|down|cross-legged|\w+ly)\s+)*" + OnTheGround +
        @")", Options);

    private static readonly Regex UpPattern = new(
        Start + @"(?:" +
        @"stands(?=$|\s+(?:back\s+)?up\b)(?!\s+up\s+(?:for|to)\b)" +
        @"|rises(?=$|\s+(?:\w+ly$|\w+ly\s+from\b|\w+ly\s+to\s+\w+\s+(?:feet|full)\b|up\b|from\b|to\s+(?:her|his|its|their)\s+(?:feet|full)\b))" +
        @"|gets\s+(?:back\s+)?(?:up\b|to\s+(?:her|his|its|their)\s+feet\b)" +
        @"|(?:springs|jumps|leaps|scrambles|clambers|struggles|climbs|hops|pushes\s+\w+sel(?:f|ves))\s+(?:back\s+)?to\s+(?:her|his|its|their)\s+feet\b" +
        @"|pushes\s+\w+sel(?:f|ves)\s+(?:up|off)\b" +
        @"|(?:slides|slips|hops|climbs|jumps|scoots|pushes)\s+(?:down\s+|up\s+)?(?:off|from)\s+(?:of\s+)?" + OnASeat +
        @"|leaves\s+" + OnASeat +
        @")", Options);

    private static readonly Regex MovesPattern = new(@"\b(?:down|onto|into|joins|pulls)\b|\bto\s+the\s+(?:[\w'-]+\s+)?" + GroundWord + @"\b|^\W*(?:\w+ly\s+)*(?:takes|finds|has|claims)\b", Options);

    // What can follow by itself when the part before it is taken out: a verb in the third person
    private static readonly Regex VerbFirst = new(
        Start + @"(?!(?:his|hers|its|this|as|us|is|was|across|towards|always|perhaps|besides|eyes|arms|hands|legs|knees|shoulders|fingers|lips|brows|boots|cheeks|strings|elbows|skirts|papers|voices|flames)\b)[a-z]{2,}s\b", Options);

    private static readonly Regex SeatPattern = new(@"\b(an?\s+)?((?:[\w'-]+\s+)?)(" + SeatWord + @")(s?)\b", Options);
    private static readonly Regex OtherPlace = new(@"\b(on|onto|upon)\s+(?!" + OnASeat + @").+?(?=$|\s+(?:by|near|beside|next|with|at|in|opposite)\b)", Options);
    private static readonly Regex Beside = new(@"\b(?:by|near|beside|next to|at|opposite|against|close to|closest to|in front of)\s+(?:the\s+|an?\s+|her\s+|his\s+)?([\w'-]+(?:\s+[\w'-]+)?)", Options);

    private static readonly Regex GroundPattern = new(OnTheGround, Options);
    private static readonly Regex Place = new(@"\b(?:on|onto|upon|in|into|at)\b", Options);
    private static readonly Regex IndoorsOnly = new("^(?:floor|floorboards|flagstones|rug|carpet)$", Options);

    /// <summary>The emote in its parts, each with the words that join it to the one before.</summary>
    public static List<(string Joint, string Text, PosturePart Part)> Read(string emote)
    {
        var pieces = Separator.Split(emote);
        var parts = new List<(string, string, PosturePart)>();
        for (var i = 0; i < pieces.Length; i += 2)
            parts.Add((i == 0 ? "" : pieces[i - 1], pieces[i], Of(pieces[i])));
        return parts;
    }

    private static PosturePart Of(string text) =>
        UpPattern.IsMatch(text) ? PosturePart.GetsUp
        : DownPattern.IsMatch(text) ? PosturePart.SitsDown
        : SitsPattern.IsMatch(text) ? MovesPattern.IsMatch(text) ? PosturePart.SitsDown : PosturePart.Sits
        : PosturePart.None;

    /// <summary>The kind of seat the words name, in lower case, or null. "Seat" itself names none.</summary>
    public static string? SeatNamed(string text) =>
        SeatPattern.Match(text) is { Success: true } m && !m.Groups[3].Value.Equals("seat", StringComparison.OrdinalIgnoreCase)
            ? m.Groups[3].Value.ToLowerInvariant()
            : null;

    /// <summary>Whether the words put it on the ground: "on the grass", "to the floor".</summary>
    public static bool NamesGround(string text) => GroundPattern.IsMatch(text);

    /// <summary>Whether the words leave open what it sits on: "sits down", "takes a seat by the well".</summary>
    public static bool NamesNoPlace(string text) => SeatNamed(text) is null && !Place.IsMatch(text);

    /// <summary>The same words with the ground that is really there: indoors "the grass" becomes "the floor", and outdoors "a rug" the ground.</summary>
    public static string WithGround(string text, bool outdoors) => GroundPattern.Replace(text, m =>
        IndoorsOnly.IsMatch(m.Groups[4].Value) != outdoors
            ? m.Value
            : $"{m.Groups[1].Value} the {m.Groups[3].Value}{(outdoors ? "ground" : "floor")}", 1);

    /// <summary>What it sits beside ("by the well" gives "well"), one or two words, or null.</summary>
    public static string? BesideWhat(string text) =>
        Beside.Match(text) is { Success: true } m ? m.Groups[1].Value.ToLowerInvariant() : null;

    /// <summary>The same words with the seat that is really there: "a stool by the fire" becomes "a chair by the fire".</summary>
    public static string WithSeat(string text, string kind)
    {
        if (SeatPattern.IsMatch(text))
            return SeatPattern.Replace(text, m =>
            {
                if (m.Groups[3].Value.ToLowerInvariant() is var said && (said == "seat" || said == kind))
                    return m.Value;
                var article = m.Groups[1].Value;
                var noun = m.Groups[2].Value + kind + m.Groups[4].Value;
                return article.Length > 0 ? Grammar.Indefinite(noun) : noun;
            }, 1);
        // On the grass, or on the edge of a fountain
        return OtherPlace.Replace(text, m => $"{m.Groups[1].Value} {Grammar.Indefinite(kind)}", 1);
    }

    /// <summary>
    /// The emote put together again. A part without text is left out, and with it what only hangs on to it
    /// ("sits down, crossing her legs"). Empty when nothing is left.
    /// </summary>
    public static string Join(IEnumerable<(string Joint, string? Text)> parts)
    {
        var result = "";
        var leftOut = false;
        foreach (var (joint, text) in parts)
        {
            leftOut = text is null || leftOut && !VerbFirst.IsMatch(text);
            if (leftOut)
                continue;
            result += result.Length == 0 ? text : joint + text;
        }
        return result;
    }
}
