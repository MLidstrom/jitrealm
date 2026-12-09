using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

public sealed class PasswordChangeTests : IAsyncLifetime
{
    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-players-").FullName;
    private PlayerAccountService _accounts = null!;

    public async Task InitializeAsync()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = _directory;
        _accounts = new PlayerAccountService(settings);
        await _accounts.CreateAccountAsync("alice", "old-secret");
    }

    public Task DisposeAsync()
    {
        Directory.Delete(_directory, recursive: true);
        return Task.CompletedTask;
    }

    private async Task<PasswordChange.Reply> TypeAsync(params string[] lines)
    {
        var change = new PasswordChange(_accounts, "alice");
        var reply = default(PasswordChange.Reply);
        foreach (var line in lines)
            reply = await change.AdvanceAsync(line);
        return reply;
    }

    [Fact]
    public async Task ChangesThePasswordAfterTheOldOneAndTheNewOneTwice()
    {
        var steps = new List<string?>();
        var change = new PasswordChange(_accounts, "alice");
        foreach (var line in new[] { "old-secret", "new-secret", "new-secret" })
            steps.Add((await change.AdvanceAsync(line)).Prompt);

        Assert.Equal(new[] { "New password: ", "Repeat the new password: ", null }, steps);
        Assert.True(await _accounts.ValidateCredentialsAsync("alice", "new-secret"));
        Assert.False(await _accounts.ValidateCredentialsAsync("alice", "old-secret"));
    }

    [Fact]
    public async Task WrongCurrentPasswordChangesNothing()
    {
        var reply = await TypeAsync("not-it");

        Assert.Null(reply.Prompt);
        Assert.True(await _accounts.ValidateCredentialsAsync("alice", "old-secret"));
    }

    [Fact]
    public async Task DifferingRepeatChangesNothing()
    {
        var reply = await TypeAsync("old-secret", "new-secret", "typo-secret");

        Assert.Null(reply.Prompt);
        Assert.True(await _accounts.ValidateCredentialsAsync("alice", "old-secret"));
    }

    [Fact]
    public async Task TooShortNewPasswordIsAskedForAgain()
    {
        var reply = await TypeAsync("old-secret", "abc");

        Assert.Equal("New password: ", reply.Prompt);
        Assert.NotNull(reply.Message);
    }

    [Fact]
    public async Task EmptyLineCancels()
    {
        var reply = await TypeAsync("old-secret", "");

        Assert.Null(reply.Prompt);
        Assert.True(await _accounts.ValidateCredentialsAsync("alice", "old-secret"));
    }

    [Fact]
    public void HiddenInputIsNeitherEchoedNorRemembered()
    {
        var editor = new LineEditor { HideInput = true };

        var echoes = "secret".Select(c => editor.ProcessChar(c).Echo).ToList();
        var done = editor.ProcessChar('\r');

        Assert.All(echoes, Assert.Null);
        Assert.Equal("secret", done.CompletedLine);

        editor.HideInput = false;
        var up = editor.ProcessChar('\x1b');
        editor.ProcessChar('[');
        var recalled = editor.ProcessChar('A');
        Assert.DoesNotContain("secret", recalled.Echo ?? "");
    }
}
