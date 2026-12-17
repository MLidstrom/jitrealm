using System.Diagnostics;
using System.Text.RegularExpressions;
using JitRealm.Mud;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The single-player game: the real program in its own process, with the commands piped in.
/// </summary>
public sealed class ConsoleModeTests : IAsyncLifetime
{
    private TestWorld _world = null!;

    public async Task InitializeAsync() => _world = await TestWorld.CreateAsync();

    public Task DisposeAsync()
    {
        _world.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task ANewPlayerGetsStartingMoneyOnce()
    {
        var first = await PlayAsync("2", "Consoler", "secret-pw", "secret-pw", "inventory", "quit");
        var second = await PlayAsync("1", "Consoler", "secret-pw", "inventory", "quit");

        Assert.Contains("10 gold coins", first);
        Assert.Contains("50 silver coins", first);
        Assert.Contains("10 gold coins", second);
        Assert.Contains("50 silver coins", second);
    }

    [Fact]
    public async Task TheGameGoesOnAfterThePasswordCommand()
    {
        // Piped input cannot hide what is typed, so the command only says so here
        var output = await PlayAsync("2", "Consoler", "secret-pw", "secret-pw", "password", "look", "quit");

        var after = output[output.IndexOf("needs a terminal", StringComparison.Ordinal)..];
        Assert.Contains("The Test Hub", after);
    }

    [Fact]
    public async Task ThePlayerReadsTheirOwnActionsOnce()
    {
        var output = await PlayAsync("2", "Consoler", "secret-pw", "secret-pw",
            "say hello", "emote waves.", "drop 1 gold coin", "get gold coin", "quit");

        int Times(string line) => Regex.Matches(output, Regex.Escape(line)).Count;
        Assert.Equal(1, Times("You have entered the realm."));
        Assert.Equal(1, Times("You say: hello"));
        Assert.Equal(1, Times("You emote: waves."));
        Assert.Equal(1, Times("You drop "));
        Assert.Equal(1, Times("You pick up "));
        Assert.Equal(1, Times("You have left the realm."));
        // The room shown at login is not something the player did
        Assert.Equal(0, Times("You look around."));
        Assert.DoesNotContain("Consoler says", output);
    }

    private async Task<string> PlayAsync(params string[] lines)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = _world.Root,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add(typeof(CommandLoop).Assembly.Location);
        start.Environment["JITREALM_Paths__WorldDirectory"] = _world.Root;
        start.Environment["JITREALM_Paths__PlayersDirectory"] = Path.Combine(_world.Root, "players");
        start.Environment["JITREALM_Paths__SaveDirectory"] = Path.Combine(_world.Root, "save");
        start.Environment["JITREALM_Paths__StartRoom"] = TestWorld.Hub;
        start.Environment["JITREALM_Memory__Enabled"] = "false";
        start.Environment["JITREALM_Llm__Enabled"] = "false";

        using var game = Process.Start(start)!;
        var output = game.StandardOutput.ReadToEndAsync();
        var errors = game.StandardError.ReadToEndAsync();
        foreach (var line in lines)
            await game.StandardInput.WriteLineAsync(line);
        game.StandardInput.Close();

        try
        {
            await game.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(60));
        }
        catch (TimeoutException)
        {
            game.Kill(entireProcessTree: true);
            throw;
        }

        Assert.True(game.ExitCode == 0, $"The game ended with {game.ExitCode}:\n{await output}\n{await errors}");
        return Regex.Replace(await output, @"\x1B\[[0-9;?]*[A-Za-z]", "");
    }
}
