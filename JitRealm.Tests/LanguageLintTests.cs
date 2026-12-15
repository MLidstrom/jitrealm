using System.Text.RegularExpressions;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Looks through the source for the language mistakes docs/LANGUAGE_GUIDE.md rules out, so they do not come back.
/// A line that breaks a rule on purpose ends with <c>// language-lint: ok</c>.
/// </summary>
public class LanguageLintTests
{
    private static readonly string[] Roots = ["Mud", "World"];

    private static IEnumerable<(string File, int Line, string Text)> SourceLines()
    {
        foreach (var root in Roots)
        {
            var dir = Path.Combine(Repository.Root, root);
            foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                    file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
                    continue;

                var relative = Path.GetRelativePath(Repository.Root, file).Replace('\\', '/');
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Contains("language-lint: ok")) continue;
                    yield return (relative, i + 1, lines[i]);
                }
            }
        }
    }

    private static List<string> Find(Regex pattern, params string[] allowedFiles) =>
        SourceLines()
            .Where(l => !allowedFiles.Contains(l.File) && pattern.IsMatch(l.Text))
            .Select(l => $"{l.File}:{l.Line}: {l.Text.Trim()}")
            .ToList();

    [Fact]
    public void NoTextStartsWithAnItemOrLivingShortDescription()
    {
        var found = Find(new Regex("""\$"\{[^}"]*(ShortDescription|GetObjectName\([^}]*\))\}"""));
        Assert.True(found.Count == 0, "Use Names.For for a name that starts a text:\n" + string.Join("\n", found));
    }

    [Fact]
    public void NoLocalArticleOrCapitalHelpers()
    {
        var found = Find(
            new Regex(@"(static|private|protected)\s+[\w<>?]+\s+(AddArticle|Capitalised|Capitalise|StripArticle|WithArticle)\s*\("),
            "Mud/Text/Grammar.cs", "Mud/Text/Names.cs", "Mud/ItemFormatter.cs");
        Assert.True(found.Count == 0, "Use Grammar instead of a local helper:\n" + string.Join("\n", found));
    }

    [Fact]
    public void SaysIsBuiltOnlyWhereItIsOwned()
    {
        var found = Find(
            new Regex("""\$".*\{[^}]+\} says: """),
            "Mud/Text/MessageText.cs", "Mud/AI/ILlmNpc.cs",
            "Mud/Formatting/MudFormatter.cs", "Mud/Formatting/PlainTextFormatter.cs");
        Assert.True(found.Count == 0, "Build 'says:' in MessageText:\n" + string.Join("\n", found));
    }
}
