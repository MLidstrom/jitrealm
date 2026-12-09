using JitRealm.Mud.Configuration;
using Xunit;

namespace JitRealm.Tests;

public sealed class DataPathTests
{
    [Fact]
    public void ARelativePathIsTakenFromTheWorkingDirectory()
    {
        var work = Path.Combine(Path.GetTempPath(), "jitrealm-work");

        Assert.Equal(Path.Combine(work, "save"), DataPath.Resolve("save", work));
    }

    [Fact]
    public void ARootedPathIsUsedAsItIs()
    {
        var rooted = Path.Combine(Path.GetTempPath(), "elsewhere", "save");

        Assert.Equal(rooted, DataPath.Resolve(rooted, Path.Combine(Path.GetTempPath(), "jitrealm-work")));
    }
}
