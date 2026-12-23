using System.Text.Json;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using JitRealm.Mud.Social;
using Xunit;

namespace JitRealm.Tests;

/// <summary>Player names come from whoever is connected and end up in file paths.</summary>
public sealed class PlayerNamePathTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("jitrealm-paths-").FullName;
    private readonly PlayerAccountService _service;

    public PlayerNamePathTests()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = Path.Combine(_root, "players");
        _service = new PlayerAccountService(settings);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    // A file outside the players directory that looks like an account
    private string PlantAccount(string name)
    {
        var path = Path.Combine(_root, "outside.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new { name }));
        return path[..^".json".Length];
    }

    [Theory]
    [InlineData("")]
    [InlineData("..")]
    [InlineData(@"..\x")]
    [InlineData("../../x")]
    [InlineData(@"C:\x")]
    [InlineData(@"\\host\share")]
    [InlineData("/etc/x")]
    [InlineData("alice\n")]
    [InlineData("nul")]
    [InlineData("COM1")]
    public async Task ANameThatIsNotAPlayerNameReachesNoFile(string name)
    {
        Assert.False(await _service.PlayerExistsAsync(name));
        Assert.Null(await _service.LoadPlayerDataAsync(name));
        Assert.False(await _service.UpdateAsync(name, _ => { }));
        Assert.False(await _service.ValidateCredentialsAsync(name, "password1"));
        Assert.False(await _service.RemoveSshKeyAsync(name, 1));
        Assert.Throws<ArgumentException>(() => _service.GetPlayerFilePath(name));
        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.SavePlayerDataAsync(name, new PlayerAccountData { Name = name }));
        Assert.NotNull(PlayerAccountService.ValidatePlayerName(name));
    }

    [Fact]
    public async Task AFileOutsideThePlayersDirectoryIsNotReadAsAnAccount()
    {
        var path = PlantAccount("alice");

        Assert.False(await _service.PlayerExistsAsync(path));
        Assert.Null(await _service.LoadPlayerDataAsync(path));
        Assert.Null(await new MailService(_service).FindPlayerAsync(path));
    }

    [Fact]
    public async Task AnAccountFileThatNamesAnotherAccountIsNotUsed()
    {
        var victim = PlantAccount("alice") + ".json";
        var before = File.ReadAllText(victim);
        await _service.CreateAccountAsync("mallory", "password1");
        File.WriteAllText(_service.GetPlayerFilePath("mallory"),
            JsonSerializer.Serialize(new { name = victim[..^".json".Length] }));

        var result = await new MailService(_service).SendAsync("bob", "mallory", "hello");

        Assert.Equal(MailSendResult.NoSuchPlayer, result);
        Assert.Equal(before, File.ReadAllText(victim));
    }
}
