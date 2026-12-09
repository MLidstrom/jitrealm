using System.Security.Cryptography;
using JitRealm.Mud.Network.Ssh;
using Xunit;

namespace JitRealm.Tests;

public sealed class SshHostKeyTests : IDisposable
{
    // A throwaway key made with ssh-keygen only for this test, and the fingerprint
    // "ssh-keygen -l" printed for it. It protects nothing.
    private const string ReferencePem = """
        -----BEGIN PRIVATE KEY-----
        MIGHAgEAMBMGByqGSM49AgEGCCqGSM49AwEHBG0wawIBAQQgbc58ZibbTzNTR29X
        Dc7OuA6nMf68Sn1sN27cfkCN9JahRANCAAQYfmb3gpby99W1167JhlXwVA6d2mtC
        lnasgT9I3NanQlE2NknxsSpJHkjZf0h5ZgsuvF5L6VCH1HJKYi4ED9j6
        -----END PRIVATE KEY-----
        """;

    private const string ReferenceFingerprint = "SHA256:OVhVj2wpGki0WHxFe61/YXktTdB1M6w9+mVfgLdEZdA";

    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-hostkey-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string KeyPath => Path.Combine(_directory, "keys", "host.pem");

    [Fact]
    public void Fingerprint_MatchesWhatOpenSshPrints()
    {
        Assert.Equal(ReferenceFingerprint, SshHostKey.FromPem(ReferencePem).Fingerprint);
    }

    [Fact]
    public void CreatesTheKeyOnFirstUse_IncludingItsFolder()
    {
        var key = SshHostKey.LoadOrCreate(KeyPath);

        Assert.True(File.Exists(KeyPath));
        Assert.StartsWith("SHA256:", key.Fingerprint);
        Assert.Equal(7 + 43, key.Fingerprint.Length);
        Assert.False(File.Exists(KeyPath + ".tmp"));
    }

    [Fact]
    public void KeepsTheSameKeyAcrossRestarts()
    {
        var first = SshHostKey.LoadOrCreate(KeyPath);
        var second = SshHostKey.LoadOrCreate(KeyPath);

        Assert.Equal(first.Fingerprint, second.Fingerprint);
        Assert.Equal(first.Pem, second.Pem);
    }

    [Fact]
    public void TheCreatedKeyIsAUsableP256Key()
    {
        var key = SshHostKey.LoadOrCreate(KeyPath);

        using var ecdsa = ECDsa.Create();
        ecdsa.ImportFromPem(key.Pem);
        Assert.Equal(256, ecdsa.KeySize);
    }

    [Fact]
    public void ADamagedFileIsReportedAndNotReplaced()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(KeyPath)!);
        File.WriteAllText(KeyPath, "this is not a key");

        var error = Assert.Throws<InvalidDataException>(() => SshHostKey.LoadOrCreate(KeyPath));

        Assert.Contains("left untouched", error.Message);
        Assert.Equal("this is not a key", File.ReadAllText(KeyPath));
    }

    [Fact]
    public void AKeyOnAnotherCurveIsRefused()
    {
        using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        Directory.CreateDirectory(Path.GetDirectoryName(KeyPath)!);
        File.WriteAllText(KeyPath, p384.ExportPkcs8PrivateKeyPem());

        Assert.Throws<InvalidDataException>(() => SshHostKey.LoadOrCreate(KeyPath));
    }

    [Fact]
    public void OnUnix_OnlyTheOwnerCanReadTheKey()
    {
        if (OperatingSystem.IsWindows())
            return;

        SshHostKey.LoadOrCreate(KeyPath);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(KeyPath));
    }
}
