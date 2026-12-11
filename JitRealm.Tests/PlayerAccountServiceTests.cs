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
    public async Task SetPassword_ReplacesThePasswordAndKeepsTheRestOfTheAccount()
    {
        var created = await _service.CreateAccountAsync("alice", "old-secret");
        created.IsWizard = true;
        await _service.SavePlayerDataAsync("alice", created);

        await _service.SetPasswordAsync("alice", "new-secret");

        Assert.False(await _service.ValidateCredentialsAsync("alice", "old-secret"));
        Assert.True(await _service.ValidateCredentialsAsync("alice", "new-secret"));
        Assert.True((await _service.LoadPlayerDataAsync("alice"))!.IsWizard);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.SetPasswordAsync("bob", "whatever"));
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

    [Fact]
    public async Task CreateAccount_UsesVersionedPbkdf2Hash()
    {
        var account = await _service.CreateAccountAsync("alice", "secret");

        Assert.StartsWith("pbkdf2-sha256$600000$", account.PasswordHash);
    }

    // Older accounts use SHA256(salt + password)
    private async Task<string> SaveSha256AccountAsync()
    {
        var salt = Enumerable.Range(0, 16).Select(i => (byte)i).ToArray();
        var hash = SHA256.HashData(salt.Concat(Encoding.UTF8.GetBytes("secret")).ToArray());
        await _service.SavePlayerDataAsync("olduser", new PlayerAccountData
        {
            Name = "olduser",
            PasswordSalt = Convert.ToBase64String(salt),
            PasswordHash = Convert.ToBase64String(hash),
            IsWizard = true
        });

        return Convert.ToBase64String(hash);
    }

    [Fact]
    public async Task ValidateCredentials_UpgradesSha256AccountOnLogin()
    {
        await SaveSha256AccountAsync();

        Assert.True(await _service.ValidateCredentialsAsync("olduser", "secret"));

        var upgraded = await _service.LoadPlayerDataAsync("olduser");
        Assert.StartsWith("pbkdf2-sha256$", upgraded!.PasswordHash);
        Assert.True(upgraded.IsWizard); // other data is preserved
        Assert.True(await _service.ValidateCredentialsAsync("olduser", "secret"));
    }

    [Fact]
    public async Task ValidateCredentials_LeavesSha256AccountAloneOnWrongPassword()
    {
        var original = await SaveSha256AccountAsync();

        Assert.False(await _service.ValidateCredentialsAsync("olduser", "wrong"));

        Assert.Equal(original, (await _service.LoadPlayerDataAsync("olduser"))!.PasswordHash);
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("pbkdf2-sha256$abc$AAAA")]
    [InlineData("md5$1000$AAAA")]
    [InlineData("")]
    public async Task ValidateCredentials_RejectsCorruptHash(string storedHash)
    {
        await _service.SavePlayerDataAsync("broken", new PlayerAccountData
        {
            Name = "broken",
            PasswordSalt = "AAAAAAAAAAAAAAAAAAAAAA==",
            PasswordHash = storedHash
        });

        Assert.False(await _service.ValidateCredentialsAsync("broken", "secret"));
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
    [InlineData("abcdefgh", true)]
    [InlineData("abcdefg", false)]
    [InlineData("        ", false)]
    public void ValidatePassword_EnforcesRules(string password, bool valid)
    {
        Assert.Equal(valid, PlayerAccountService.ValidatePassword(password) is null);
    }

    [Theory]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void ValidatePassword_LimitsTheLength(int length, bool valid)
    {
        Assert.Equal(valid, PlayerAccountService.ValidatePassword(new string('a', length)) is null);
    }

    [Fact]
    public async Task AnAccountFileWrittenWithUtcTimesIsStillRead()
    {
        await _service.CreateAccountAsync("alice", "secret");
        var path = Directory.GetFiles(_directory, "alice.json", SearchOption.AllDirectories).Single();
        File.WriteAllText(path, """{"name":"alice","createdAt":"2025-03-01T10:20:30.5Z","lastLogin":"2025-03-02T11:00:00Z"}""");

        var account = (await _service.LoadPlayerDataAsync("alice"))!;

        Assert.Equal(new DateTimeOffset(2025, 3, 1, 10, 20, 30, 500, TimeSpan.Zero), account.CreatedAt);
        Assert.Equal(TimeSpan.Zero, account.LastLogin.Offset);
    }

    [Fact]
    public async Task ChangesMadeAtTheSameTimeAreAllKept()
    {
        await _service.CreateAccountAsync("alice", "secret");

        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(() =>
            _service.UpdateAsync("alice", account => account.Inventory.Add($"item{i}")))));

        Assert.Equal(20, (await _service.LoadPlayerDataAsync("alice"))!.Inventory.Count);
    }

    [Fact]
    public async Task UpdatingAMissingAccountSaysSo()
    {
        Assert.False(await _service.UpdateAsync("nobody", _ => { }));
    }
}
