using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using JitRealm.Mud;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network;
using JitRealm.Mud.Network.Ssh;
using JitRealm.Mud.Players;
using Renci.SshNet;
using Renci.SshNet.Common;
using Renci.SshNet.Security;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// Runs a real SSH server on loopback and connects to it with an independent SSH client.
/// </summary>
public sealed class SshListenerTests : IAsyncLifetime
{
    private const string Password = "right-password";

    private readonly string _directory = Directory.CreateTempSubdirectory("jitrealm-ssh-").FullName;
    private readonly List<IDisposable> _disposables = new();
    private PlayerAccountService _accounts = null!;
    private BanManager _bans = null!;
    private SshHostKey _hostKey = null!;
    private SshListener _listener = null!;
    private int _port;

    public async Task InitializeAsync()
    {
        var settings = new DriverSettings();
        settings.Paths.PlayersDirectory = Path.Combine(_directory, "players");
        _accounts = new PlayerAccountService(settings);
        await _accounts.CreateAccountAsync("alice", Password, "alice@example.com");
        _bans = new BanManager(Path.Combine(_directory, "save"));
        _hostKey = SshHostKey.LoadOrCreate(Path.Combine(_directory, "hostkeys", "host.pem"));
        StartListener(new SshSettings());
    }

    public Task DisposeAsync()
    {
        foreach (var disposable in _disposables.AsEnumerable().Reverse())
        {
            try { disposable.Dispose(); } catch { }
        }
        _listener.Dispose();
        try { Directory.Delete(_directory, recursive: true); } catch { }
        return Task.CompletedTask;
    }

    private void StartListener(SshSettings settings)
    {
        _listener?.Dispose();

        _port = TestPlayer.FreePort();

        settings.Port = _port;
        settings.BindAddress = "127.0.0.1";
        var authenticator = new PlayerAuthenticator(_accounts, () => _bans, new LoginThrottle());
        _listener = new SshListener(settings, _hostKey, authenticator, "https://play.example.com");
        _listener.Start();
    }

    private SshClient Client(string user = "alice@example.com", string password = Password)
    {
        var client = new SshClient("127.0.0.1", _port, user, password);
        client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(10);
        _disposables.Add(client);
        return client;
    }

    private async Task<SshLogin> NextLoginAsync()
    {
        var end = DateTime.UtcNow.AddSeconds(20);
        while (DateTime.UtcNow < end)
        {
            var login = _listener.TakePendingLogins().FirstOrDefault();
            if (login is not null)
                return login;
            await Task.Delay(20);
        }
        throw new TimeoutException("No SSH login arrived.");
    }

    /// <summary>
    /// A game session that stays open until the test is over, so that the client closes its shell
    /// first. If the server closes the channel while the client is closing it, SSH.NET deadlocks
    /// between the locks of its channel and its ShellStream.
    /// </summary>
    private TelnetSession OpenSession(SshLogin login)
    {
        var session = new TelnetSession(login.Transport, "ssh-test");
        _disposables.Add(session);
        return session;
    }

    private static async Task<string?> NextLineAsync(TelnetSession session)
    {
        var end = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < end)
        {
            var line = await session.ReadLineAsync();
            if (line is not null)
                return line;
            await Task.Delay(10);
        }
        return null;
    }

    [Fact]
    public async Task APlayerLogsInAndTalksToTheGameSession()
    {
        using var client = Client();
        client.Connect();
        using var shell = client.CreateShellStream("xterm", 100, 30, 0, 0, 1024);

        var login = await NextLoginAsync();
        Assert.Equal("alice", login.PlayerName);

        var session = OpenSession(login);
        session.EnableLineEditMode();

        shell.Write("look\r");
        Assert.Equal("look", await NextLineAsync(session));

        await session.WriteLineAsync("You see a path.");
        Assert.Contains("You see a path.", shell.Expect("You see a path.", TimeSpan.FromSeconds(15), 4096));
    }

    private async Task<PrivateKeyFile> AuthorizeNewRsaKeyAsync(string player)
    {
        using var rsa = RSA.Create(2048);
        var pem = rsa.ExportRSAPrivateKeyPem();
        var key = new PrivateKeyFile(new MemoryStream(Encoding.ASCII.GetBytes(pem)));
        var blob = key.HostKeyAlgorithms.First(a => a.Name == "ssh-rsa").Data;
        var line = "ssh-rsa " + Convert.ToBase64String(blob) + " test";
        Assert.Null(await _accounts.AddSshKeyAsync(player, line));
        return key;
    }

    [Fact]
    public async Task APlayerLogsInWithAnAuthorizedKey()
    {
        var key = await AuthorizeNewRsaKeyAsync("alice");
        using var client = new SshClient("127.0.0.1", _port, "alice@example.com", key);
        _disposables.Add(client);

        client.Connect();
        using var shell = client.CreateShellStream("xterm", 80, 24, 0, 0, 1024);

        Assert.Equal("alice", (await NextLoginAsync()).PlayerName);
    }

    [Fact]
    public async Task AKeyThatIsNotAuthorizedIsRefused()
    {
        await AuthorizeNewRsaKeyAsync("alice");
        using var rsa = RSA.Create(2048);
        var stranger = new PrivateKeyFile(new MemoryStream(Encoding.ASCII.GetBytes(rsa.ExportRSAPrivateKeyPem())));
        using var client = new SshClient("127.0.0.1", _port, "alice@example.com", stranger);
        _disposables.Add(client);

        Assert.Throws<SshAuthenticationException>(() => client.Connect());
    }

    [Fact]
    public async Task AClientThatOffersSomeoneElsesKeyWithoutOwningItIsRefused()
    {
        // The attacker knows alice's public key but signs with a key of their own.
        var victim = await AuthorizeNewRsaKeyAsync("alice");
        using var rsa = RSA.Create(2048);
        var attacker = new PrivateKeyFile(new MemoryStream(Encoding.ASCII.GetBytes(rsa.ExportRSAPrivateKeyPem())));
        var victimAlgorithm = victim.HostKeyAlgorithms.First(a => a.Name == "ssh-rsa");
        var signer = attacker.HostKeyAlgorithms.First(a => a.Name == "ssh-rsa");
        var forged = new ForgedKeySource(new ForgedAlgorithm("ssh-rsa", victimAlgorithm.Data, signer));

        using var client = new SshClient(new ConnectionInfo("127.0.0.1", _port, "alice@example.com", new PrivateKeyAuthenticationMethod("alice", forged)));
        _disposables.Add(client);

        Assert.Throws<SshAuthenticationException>(() => client.Connect());
    }

    private sealed class ForgedKeySource(HostAlgorithm algorithm) : IPrivateKeySource
    {
        public IReadOnlyCollection<HostAlgorithm> HostKeyAlgorithms { get; } = [algorithm];
    }

    /// <summary>
    /// Presents one key's public data but signs with another key.
    /// </summary>
    private sealed class ForgedAlgorithm(string name, byte[] data, HostAlgorithm signer) : HostAlgorithm(name)
    {
        public override byte[] Data => data;
        public override byte[] Sign(byte[] input) => signer.Sign(input);
        public override bool VerifySignature(byte[] input, byte[] signature) => false;
    }

    [Fact]
    public void TheUserNewIsSentToTheWebClient()
    {
        using var client = Client("new", "anything");

        var refused = Assert.ThrowsAny<SshException>(() => client.Connect());

        Assert.Contains("https://play.example.com", refused.ToString());
    }

    [Fact]
    public async Task APlayerWithAnAddressLogsInWithItAndNotWithTheName()
    {
        Assert.ThrowsAny<SshException>(() => Client("alice").Connect());

        using var client = Client("Alice@Example.com");
        client.Connect();
        using var shell = client.CreateShellStream("xterm", 80, 24, 0, 0, 1024);

        Assert.Equal("alice", (await NextLoginAsync()).PlayerName);
    }

    private static async Task<bool> DisconnectedWithinAsync(SshClient client, int seconds)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        while (client.IsConnected && DateTime.UtcNow < end)
            await Task.Delay(50);
        return !client.IsConnected;
    }

    [Fact]
    public async Task AConnectionThatNeverOpensAShellIsClosed()
    {
        StartListener(new SshSettings { LoginTimeoutSeconds = 2 });
        using var client = Client();
        client.Connect();

        Assert.True(await DisconnectedWithinAsync(client, 15));
    }

    [Fact]
    public async Task TheConnectionEndsWhenTheGameClosesTheShell()
    {
        using var client = Client();
        client.Connect();
        using var shell = client.CreateShellStream("xterm", 80, 24, 0, 0, 1024);
        var session = OpenSession(await NextLoginAsync());

        await session.CloseAsync();

        Assert.True(await DisconnectedWithinAsync(client, 15));
    }

    [Fact]
    public void RegistrationStopsAfterThreeNewAccountsFromOneAddress()
    {
        var authenticator = new PlayerAuthenticator(_accounts, () => _bans, new LoginThrottle());
        for (var i = 0; i < 3; i++)
        {
            Assert.False(authenticator.IsRegistrationBlocked("1.2.3.4"));
            authenticator.RecordRegistration("1.2.3.4");
        }

        Assert.True(authenticator.IsRegistrationBlocked("1.2.3.4"));
        Assert.False(authenticator.IsRegistrationBlocked("5.6.7.8"));
    }

    [Fact]
    public void TheNumberOfNewAccountsPerAddressCanBeChanged()
    {
        var authenticator = new PlayerAuthenticator(_accounts, () => _bans, new LoginThrottle(), registrationsPerHour: 5);
        for (var i = 0; i < 5; i++)
        {
            Assert.False(authenticator.IsRegistrationBlocked("1.2.3.4"));
            authenticator.RecordRegistration("1.2.3.4");
        }

        Assert.True(authenticator.IsRegistrationBlocked("1.2.3.4"));
    }

    [Theory]
    [InlineData("new")]
    [InlineData("NEW")]
    public void NoPlayerCanBeCalledNew(string name)
    {
        Assert.NotNull(PlayerAccountService.ValidatePlayerName(name));
    }

    [Fact]
    public async Task AnAuthorizedKeyDoesNotWorkForAnotherPlayer()
    {
        var key = await AuthorizeNewRsaKeyAsync("alice");
        await _accounts.CreateAccountAsync("dave", "right-password");
        using var client = new SshClient("127.0.0.1", _port, "dave", key);
        _disposables.Add(client);

        Assert.Throws<SshAuthenticationException>(() => client.Connect());
    }

    [Fact]
    public async Task ABannedPlayerCannotLogInWithAKey()
    {
        var key = await AuthorizeNewRsaKeyAsync("alice");
        _bans.Ban("alice", "wizard", "test");
        using var client = new SshClient("127.0.0.1", _port, "alice@example.com", key);
        _disposables.Add(client);

        Assert.Throws<SshAuthenticationException>(() => client.Connect());
    }

    [Fact]
    public void TheServerPresentsItsHostKey()
    {
        using var client = Client();
        string? seen = null;
        client.HostKeyReceived += (_, e) => seen = "SHA256:" + e.FingerPrintSHA256;

        client.Connect();

        Assert.Equal(_hostKey.Fingerprint, seen);
    }

    [Fact]
    public void AClientThatDoesNotTrustTheHostKeyIsNotLoggedIn()
    {
        using var client = Client();
        client.HostKeyReceived += (_, e) => e.CanTrust = false;

        Assert.ThrowsAny<SshException>(() => client.Connect());
    }

    [Fact]
    public void TheKeyExchangeIsPostQuantumWhenThisMachineSupportsIt()
    {
        using var client = Client();
        client.Connect();

        var negotiated = client.ConnectionInfo.CurrentKeyExchangeAlgorithm;

        if (MLKem.IsSupported)
            Assert.Equal("mlkem768x25519-sha256", negotiated);
        else
            Assert.NotEqual("mlkem768x25519-sha256", negotiated); // the server must not offer what it cannot do
    }

    [Theory]
    [InlineData("alice", "wrong")]
    [InlineData("nobody", Password)]
    [InlineData("../alice", Password)]
    public void WrongCredentialsAreRefused(string user, string password)
    {
        using var client = Client(user, password);

        Assert.Throws<SshAuthenticationException>(() => client.Connect());
    }

    [Fact]
    public void ABannedPlayerCannotLogIn()
    {
        _bans.Ban("alice", "wizard", "test");
        using var client = Client();

        Assert.Throws<SshAuthenticationException>(() => client.Connect());
    }

    [Fact]
    public void AfterTooManyFailuresEvenTheRightPasswordIsRefused()
    {
        for (var i = 0; i < 5; i++)
        {
            using var bad = Client("alice", "wrong");
            Assert.Throws<SshAuthenticationException>(() => bad.Connect());
        }

        using var good = Client();
        Assert.ThrowsAny<SshException>(() => good.Connect());
    }

    [Fact]
    public void ACommandIsRefused()
    {
        using var client = Client();
        client.Connect();

        var command = client.CreateCommand("id");
        command.CommandTimeout = TimeSpan.FromSeconds(3);

        Assert.ThrowsAny<Exception>(() => command.Execute());
    }

    [Fact]
    public void FileTransferIsRefused()
    {
        using var sftp = new SftpClient("127.0.0.1", _port, "alice@example.com", Password);
        _disposables.Add(sftp);

        Assert.ThrowsAny<Exception>(() => sftp.Connect());
    }

    [Fact]
    public async Task PortForwardingIsRefused()
    {
        // A target the forward would reach if the server allowed it.
        var target = new TcpListener(IPAddress.Loopback, 0);
        target.Start();
        _disposables.Add(new Stopper(target));
        var targetPort = ((IPEndPoint)target.LocalEndpoint).Port;

        using var client = Client();
        client.Connect();
        var forward = new ForwardedPortLocal("127.0.0.1", 0, "127.0.0.1", (uint)targetPort);
        client.AddForwardedPort(forward);
        forward.Start();

        using var local = new TcpClient();
        await local.ConnectAsync(IPAddress.Loopback, (int)forward.BoundPort);
        await Task.Delay(1500);

        Assert.False(target.Pending(), "The server connected to the forward target.");
    }

    [Fact]
    public void OnlyOneShellPerConnection()
    {
        using var client = Client();
        client.Connect();
        using var first = client.CreateShellStream("xterm", 80, 24, 0, 0, 1024);

        Assert.ThrowsAny<Exception>(() => client.CreateShellStream("xterm", 80, 24, 0, 0, 1024));
    }

    [Fact]
    public async Task TheTerminalSizeFollowsTheClient()
    {
        using var client = Client();
        client.Connect();
        using var shell = client.CreateShellStream("xterm", 100, 30, 0, 0, 1024);
        var login = await NextLoginAsync();
        Assert.Equal((100, 30), login.Transport.WindowSize);

        var session = OpenSession(login);
        shell.ChangeWindowSize(132, 50, 0, 0);

        var end = DateTime.UtcNow.AddSeconds(5);
        while (session.TerminalSize != (132, 50) && DateTime.UtcNow < end)
            await Task.Delay(20);
        Assert.Equal((132, 50), session.TerminalSize);
    }

    [Fact]
    public async Task ClosingTheClientEndsTheSession()
    {
        var client = Client();
        client.Connect();
        using var shell = client.CreateShellStream("xterm", 80, 24, 0, 0, 1024);
        var login = await NextLoginAsync();
        Assert.True(login.Transport.IsConnected);

        client.Disconnect();

        var end = DateTime.UtcNow.AddSeconds(5);
        while (login.Transport.IsConnected && DateTime.UtcNow < end)
            await Task.Delay(20);
        Assert.False(login.Transport.IsConnected);
    }

    [Fact]
    public async Task AConnectionThatNeverLogsInIsClosed()
    {
        StartListener(new SshSettings { LoginTimeoutSeconds = 1 });

        using var raw = new TcpClient();
        await raw.ConnectAsync(IPAddress.Loopback, _port);

        Assert.True(await ReadUntilClosedAsync(raw, TimeSpan.FromSeconds(8)), "The idle connection was not closed.");
    }

    [Fact]
    public async Task ConnectionsBeyondTheLimitAreClosed()
    {
        StartListener(new SshSettings { MaxConnections = 1 });

        using var first = new TcpClient();
        await first.ConnectAsync(IPAddress.Loopback, _port);
        await Task.Delay(300);
        using var second = new TcpClient();
        await second.ConnectAsync(IPAddress.Loopback, _port);

        Assert.True(await ReadUntilClosedAsync(second, TimeSpan.FromSeconds(8)), "The extra connection was not closed.");
    }

    private static async Task<bool> ReadUntilClosedAsync(TcpClient client, TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        var buffer = new byte[256];
        try
        {
            while (await client.GetStream().ReadAsync(buffer, cts.Token) > 0)
            {
            }
            return true;
        }
        catch (IOException)
        {
            return true; // reset
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private sealed class Stopper(TcpListener listener) : IDisposable
    {
        public void Dispose() => listener.Stop();
    }
}
