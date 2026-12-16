using JitRealm.Mud;
using JitRealm.Mud.Commands.Wizard;
using Xunit;

namespace JitRealm.Tests;

public class TextSafetyTests
{
    [Fact]
    public void Clean_RemovesControlCharactersButKeepsLines()
    {
        Assert.Equal("a[31mb\n\tc", MessageText.Clean("a\u009b[31m\u001bb\u007f\n\tc"));
    }

    [Theory]
    [InlineData("..\\..\\World2\\x.cs")]
    [InlineData("..\\World2")]
    public void ResolvePath_RefusesASiblingThatStartsLikeTheRoot(string path)
    {
        // A backslash is a separator only on Windows
        if (!OperatingSystem.IsWindows())
            return;

        var root = Path.Combine(Path.GetTempPath(), "jr", "World");

        Assert.Null(WizardFilesystem.ResolvePath("text-safety", path, root));
    }

    [Theory]
    [InlineData("/", "/")]
    [InlineData("../../rooms", "/rooms")]
    public void ResolvePath_KeepsPathsInsideTheRoot(string path, string expected)
    {
        var root = Path.Combine(Path.GetTempPath(), "jr", "World");

        Assert.Equal(expected, WizardFilesystem.ResolvePath("text-safety", path, root));
    }
}
