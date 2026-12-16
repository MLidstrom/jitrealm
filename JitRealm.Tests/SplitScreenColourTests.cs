using JitRealm.Mud.Formatting;
using Xunit;

namespace JitRealm.Tests;

public sealed class SplitScreenColourTests
{
    private const string Grey = "\u001b[90m";
    private const string Reset = "\u001b[0m";

    [Theory]
    [InlineData("first second third fourth fifth sixth seventh eighth ninth tenth")]
    [InlineData("first\nsecond")]
    public async Task AColourThatSpansRowsIsOpenedAndClosedOnEachOfThem(string text)
    {
        var written = new List<string>();
        var ui = new SplitScreenUI(s => { written.Add(s); return Task.CompletedTask; }, new MudFormatter(), width: 40);

        await ui.WriteOutputAsync(Grey + text + Reset);
        await ui.WriteOutputAsync("plain");

        Assert.True(written.Count > 2);
        Assert.All(written.SkipLast(1), row =>
        {
            Assert.Contains(Grey, row);
            Assert.Contains(Reset, row);
        });
        Assert.DoesNotContain("\u001b[", written[^1].Split("plain")[0].Split('H')[^1]);
    }
}
