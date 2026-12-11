using JitRealm.Mud;
using JitRealm.Mud.Persistence;
using Xunit;

namespace JitRealm.Tests;

public sealed class AtomicFileTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-atomic-").FullName;

    private string Target => Path.Combine(_directory, "data.json");

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private IEnumerable<string> Files() => Directory.EnumerateFiles(_directory, "*", SearchOption.AllDirectories)
        .Select(Path.GetFileName)!;

    [Fact]
    public async Task AFileIsCreatedAndThenReplaced()
    {
        var path = Path.Combine(_directory, "sub", "data.json");

        await AtomicFile.WriteTextAsync(path, "first");
        AtomicFile.WriteText(path, "second");

        Assert.Equal("second", File.ReadAllText(path));
        Assert.Equal(["data.json"], Files());
    }

    [Fact]
    public async Task AnInterruptedWriteLeavesTheOldFile()
    {
        await AtomicFile.WriteTextAsync(Target, "whole");

        await Assert.ThrowsAsync<IOException>(() => AtomicFile.WriteAsync(Target, async stream =>
        {
            await stream.WriteAsync("half"u8.ToArray());
            throw new IOException("disk full");
        }));

        Assert.Equal("whole", File.ReadAllText(Target));
        Assert.Equal(["data.json"], Files());
    }

    [Fact]
    public async Task WritesAtTheSameTimeLeaveOneWholeFile()
    {
        var contents = Enumerable.Range(0, 20).Select(i => new string((char)('a' + i), 10_000)).ToArray();

        await Task.WhenAll(contents.Select(c => Task.Run(() => AtomicFile.WriteTextAsync(Target, c))));

        Assert.Contains(File.ReadAllText(Target), contents);
        Assert.Equal(["data.json"], Files());
    }

    [Fact]
    public void ABanIsStillThereAfterARestart()
    {
        new BanManager(_directory).Ban("mallory", "wizard", "griefing");

        Assert.True(new BanManager(_directory).IsBanned("Mallory"));
        Assert.Equal(["banned_players.json"], Files());
    }
}
