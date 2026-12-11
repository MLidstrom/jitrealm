using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The server compiles the world at runtime, so the build alone does not show that the game's own
/// files compile. This loads each of them as the server would.
/// </summary>
public sealed class RealWorldCompileTests
{
    /// <summary>The defaults apply when appsettings.json does not name them.</summary>
    [Fact]
    public void TheDefaultBlueprintPathsNameRealFiles()
    {
        var paths = new JitRealm.Mud.Configuration.DriverSettings().Paths;

        Assert.True(File.Exists(Path.Combine(Repository.Root, "World", paths.StartRoom)), paths.StartRoom);
        Assert.True(File.Exists(Path.Combine(Repository.Root, "World", paths.PlayerBlueprint)), paths.PlayerBlueprint);
    }

    [Fact]
    public async Task EveryWorldFileCompiles()
    {
        var root = Path.Combine(Repository.Root, "World");

        var state = new WorldState { Objects = new ObjectManager(root, new SystemClock()) };
        var failures = new List<string>();

        foreach (var path in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var id = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
            if (id.StartsWith("std/"))
                continue; // compiled together, with the first file below

            try { await state.Objects.CloneAsync<IMudObject>(id, state); }
            catch (Exception ex) { failures.Add($"{id}: {ex.Message}"); }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }
}
