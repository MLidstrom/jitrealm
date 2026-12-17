using System.Text.RegularExpressions;

namespace JitRealm.Mud;

/// <summary>
/// The words of a happening, for one reader.
/// <list type="bullet">
/// <item><c>$N</c> who does it: "You" or "Mats" ("you" inside a sentence)</item>
/// <item><c>$vtear</c> the verb "tear": "tear" for the one doing it, "tears" for the others</item>
/// <item><c>$p</c> "your" or "their", belonging to the one doing it</item>
/// <item><c>$t</c> the target: "you" for the target, otherwise the name</item>
/// <item><c>$q</c> belonging to the target: "your" or "Tom's"</item>
/// <item><c>$o</c> the thing it is done with</item>
/// <item><c>$s</c> what was said or written, as it is</item>
/// </list>
/// The template is read once: what is put in is never read as a template.
/// </summary>
public static partial class MessageTemplate
{
    [GeneratedRegex(@"\$(?:v(?<verb>[a-z]+)|(?<token>[Nptqos]))")]
    private static partial Regex Tokens();

    public static string Render(
        string template, bool viewerActs, bool viewerIsTarget,
        string actor, string? target = null, string? thing = null, string? text = null)
    {
        var line = Fill(template, viewerActs, viewerIsTarget, actor, target, thing, text);

        // A line that begins with what somebody wrote is still left as it was written
        return template.StartsWith("$s", StringComparison.Ordinal) ? line : Grammar.Capitalize(line);
    }

    /// <summary>What someone does, without saying who: "bows to Bob." from "$vbow to $s.".</summary>
    public static string Predicate(string template, string? text = null) =>
        Fill(template, viewerActs: false, viewerIsTarget: false, "", null, null, text);

    private static string Fill(
        string template, bool viewerActs, bool viewerIsTarget,
        string actor, string? target, string? thing, string? text) =>
        Tokens().Replace(template, match =>
        {
            if (match.Groups["verb"] is { Success: true } verb)
                return Conjugate(verb.Value, viewerActs);

            return match.Groups["token"].Value switch
            {
                "N" => viewerActs ? "you" : actor,
                "p" => viewerActs ? "your" : "their",
                "t" => viewerIsTarget ? (viewerActs ? "yourself" : "you")
                    : target ?? "",
                "q" => viewerIsTarget ? "your" : target is null ? "" : Grammar.Possessive(target),
                "o" => thing ?? "",
                _ => text ?? ""
            };
        });

    private static string Conjugate(string verb, bool you) => (verb, you) switch
    {
        ("be", true) => "are",
        ("be", false) => "is",
        _ => Grammar.Verb(verb, plural: you)
    };
}
