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

    [Fact]
    public void TheWorldInTheWorkingDirectoryWinsOverTheBuildCopy()
    {
        var work = Directory.CreateTempSubdirectory("jitrealm-work-").FullName;
        var bin = Directory.CreateTempSubdirectory("jitrealm-bin-").FullName;
        try
        {
            Assert.Equal(Path.Combine(bin, "World"), DataPath.ResolveWorld("World", work, bin));

            Directory.CreateDirectory(Path.Combine(work, "World"));
            Assert.Equal(Path.Combine(work, "World"), DataPath.ResolveWorld("World", work, bin));
        }
        finally
        {
            Directory.Delete(work, recursive: true);
            Directory.Delete(bin, recursive: true);
        }
    }
}
