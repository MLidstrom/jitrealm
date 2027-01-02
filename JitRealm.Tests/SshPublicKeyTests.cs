using System.Text;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Players;
using Xunit;

namespace JitRealm.Tests;

public sealed class SshPublicKeyTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-keys-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_directory, recursive: true); } catch { }
    }

    /// <summary>
    /// A well-formed ecdsa-sha2-nistp256 key line: the blob is the length-prefixed algorithm name, curve name and point.
    /// </summary>
    internal static string Ed25519Line(byte seed = 1, string comment = "laptop")
    {
        static byte[] Field(byte[] data) => [0, 0, 0, (byte)data.Length, .. data];
        var blob = Field(Encoding.ASCII.GetBytes("ecdsa-sha2-nistp256"))
            .Concat(Field(Encoding.ASCII.GetBytes("nistp256")))
            .Concat(Field(Enumerable.Repeat(seed, 65).ToArray()))
            .ToArray();
        return $"ecdsa-sha2-nistp256 {Convert.ToBase64String(blob)} {comment}".TrimEnd();
    }

    private async Task<PlayerAccountService> AccountsWithAliceAsync()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = Path.Combine(_directory, "players");
        var accounts = new PlayerAccountService(settings);
        await accounts.CreateAccountAsync("alice", "right-password");
        return accounts;
    }

    [Fact]
    public void AValidLineParsesAndRoundTrips()
    {
        var line = Ed25519Line();

        Assert.Null(SshPublicKey.TryParse(line, out var key));

        Assert.Equal("ecdsa-sha2-nistp256", key.Algorithm);
        Assert.Equal("laptop", key.Comment);
        Assert.Equal(line, key.ToLine());
        Assert.StartsWith("SHA256:", key.Fingerprint);
        Assert.DoesNotContain("=", key.Fingerprint);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ecdsa-sha2-nistp256")]
    [InlineData("ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")] // not supported by the server
    [InlineData("ssh-dss AAAAB3NzaC1kc3M=")]                 // unsupported type
    [InlineData("ecdsa-sha2-nistp256 not*base64")]
    [InlineData("ecdsa-sha2-nistp256 AAAA")]                    // too short
    public void BadLinesAreRefused(string line)
    {
        Assert.NotNull(SshPublicKey.TryParse(line, out _));
    }

    [Fact]
    public void TheBlobMustNameTheSameAlgorithmAsTheLine()
    {
        var line = Ed25519Line().Replace("ecdsa-sha2-nistp256 ", "ssh-rsa ");

        Assert.NotNull(SshPublicKey.TryParse(line, out _));
    }

    [Fact]
    public void ControlCharactersAreRemovedFromTheComment()
    {
        var line = Ed25519Line(comment: "a\u001b[31mb");

        Assert.Null(SshPublicKey.TryParse(line, out var key));

        Assert.DoesNotContain('\u001b', key.Comment);
    }

    [Fact]
    public async Task KeysCanBeAddedListedAndRemoved()
    {
        var accounts = await AccountsWithAliceAsync();

        Assert.Null(await accounts.AddSshKeyAsync("alice", Ed25519Line(1)));
        Assert.Null(await accounts.AddSshKeyAsync("alice", Ed25519Line(2, "desktop")));
        Assert.Null(await accounts.AddSshKeyAsync("alice", Ed25519Line(1, "again"))); // already there
        Assert.Equal(2, (await accounts.GetSshKeysAsync("alice")).Count);

        Assert.True(await accounts.RemoveSshKeyAsync("alice", 1));
        Assert.False(await accounts.RemoveSshKeyAsync("alice", 5));
        Assert.Equal("desktop", Assert.Single(await accounts.GetSshKeysAsync("alice")).Comment);
    }

    [Fact]
    public async Task ThereIsALimitOnTheNumberOfKeys()
    {
        var accounts = await AccountsWithAliceAsync();
        for (byte i = 1; i <= PlayerAccountService.MaxSshKeys; i++)
            Assert.Null(await accounts.AddSshKeyAsync("alice", Ed25519Line(i)));

        Assert.NotNull(await accounts.AddSshKeyAsync("alice", Ed25519Line(99)));
    }

    [Fact]
    public async Task OnlyAnAuthorizedKeyLogsIn()
    {
        var accounts = await AccountsWithAliceAsync();
        await accounts.AddSshKeyAsync("alice", Ed25519Line(1));
        var authenticator = new PlayerAuthenticator(accounts, () => null, new LoginThrottle());
        SshPublicKey.TryParse(Ed25519Line(1), out var good);
        SshPublicKey.TryParse(Ed25519Line(2), out var other);

        Assert.Equal(LoginResult.Success, (await authenticator.AuthenticateKeyAsync("alice", good.Blob, "1.2.3.4")).Result);
        Assert.Equal(LoginResult.InvalidCredentials, (await authenticator.AuthenticateKeyAsync("alice", other.Blob, "1.2.3.4")).Result);
        Assert.Equal(LoginResult.InvalidCredentials, (await authenticator.AuthenticateKeyAsync("bob", good.Blob, "1.2.3.4")).Result);
        Assert.Equal(LoginResult.InvalidCredentials, (await authenticator.AuthenticateKeyAsync("../alice", good.Blob, "1.2.3.4")).Result);
    }

    [Fact]
    public async Task AKeyOfAnotherPlayerDoesNotLogIn()
    {
        var accounts = await AccountsWithAliceAsync();
        await accounts.CreateAccountAsync("carol", "right-password");
        await accounts.AddSshKeyAsync("carol", Ed25519Line(7));
        var authenticator = new PlayerAuthenticator(accounts, () => null, new LoginThrottle());
        SshPublicKey.TryParse(Ed25519Line(7), out var carolsKey);

        Assert.Equal(LoginResult.InvalidCredentials, (await authenticator.AuthenticateKeyAsync("alice", carolsKey.Blob, null)).Result);
    }
}
