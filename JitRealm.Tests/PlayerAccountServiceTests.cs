using System.Security.Cryptography;
using System.Text;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

public sealed class PlayerAccountServiceTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-players-").FullName;
    private readonly PlayerAccountService _service;

    public PlayerAccountServiceTests()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = _directory;
        _service = new PlayerAccountService(settings);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task CreateAccount_StoresFileUnderFirstLetterWithoutPlainPassword()
    {
        await _service.CreateAccountAsync("Alice", "secret-password");

        var path = Path.Combine(_directory, "a", "alice", "alice.json");
        Assert.True(File.Exists(path));
        Assert.DoesNotContain("secret-password", await File.ReadAllTextAsync(path));
        Assert.True(await _service.PlayerExistsAsync("ALICE"));
        Assert.True(_service.AnyPlayersExist());
    }

    [Fact]
    public async Task ValidateCredentials_AcceptsOnlyTheRightPassword()
    {
        await _service.CreateAccountAsync("alice", "secret");

        Assert.True(await _service.ValidateCredentialsAsync("Alice", "secret"));
        Assert.False(await _service.ValidateCredentialsAsync("alice", "Secret"));
        Assert.False(await _service.ValidateCredentialsAsync("bob", "secret"));
    }

    [Fact]
    public async Task CreateAccount_SaltsEachAccountSeparately()
    {
        var alice = await _service.CreateAccountAsync("alice", "secret");
        var bob = await _service.CreateAccountAsync("bob", "secret");

        Assert.NotEqual(alice.PasswordSalt, bob.PasswordSalt);
        Assert.NotEqual(alice.PasswordHash, bob.PasswordHash);
    }

    // Existing accounts use SHA256(salt + password). They must keep working
    // when the hashing is upgraded (item 1.2 in the review plan).
    [Fact]
    public async Task ValidateCredentials_AcceptsExistingSha256Account()
    {
        var salt = Enumerable.Range(0, 16).Select(i => (byte)i).ToArray();
        var hash = SHA256.HashData(salt.Concat(Encoding.UTF8.GetBytes("secret")).ToArray());
        await _service.SavePlayerDataAsync("olduser", new PlayerAccountData
        {
            Name = "olduser",
            PasswordSalt = Convert.ToBase64String(salt),
            PasswordHash = Convert.ToBase64String(hash)
        });

        Assert.True(await _service.ValidateCredentialsAsync("olduser", "secret"));
    }

    [Theory]
    [InlineData("bob", true)]
    [InlineData("Alice99", true)]
    [InlineData("abcdefghijklmnopqrst", true)]
    [InlineData("", false)]
    [InlineData("ab", false)]
    [InlineData("abcdefghijklmnopqrstu", false)]
    [InlineData("9lives", false)]
    [InlineData("bad name", false)]
    [InlineData("../etc", false)]
    public void ValidatePlayerName_EnforcesRules(string name, bool valid)
    {
        Assert.Equal(valid, PlayerAccountService.ValidatePlayerName(name) is null);
    }

    [Theory]
    [InlineData("abcd", true)]
    [InlineData("abc", false)]
    [InlineData("    ", false)]
    public void ValidatePassword_EnforcesRules(string password, bool valid)
    {
        Assert.Equal(valid, PlayerAccountService.ValidatePassword(password) is null);
    }
}
