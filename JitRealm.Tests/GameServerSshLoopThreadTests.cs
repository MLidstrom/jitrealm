using System.Net.Sockets;
using JitRealm.Mud;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network;
using JitRealm.Mud.Persistence;
using JitRealm.Mud.Players;
using Renci.SshNet;
using Renci.SshNet.Common;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// The same SSH tests, with the server started inside the game loop thread as Program.cs does.
/// </summary>
public sealed class GameServerSshLoopThreadTests : IAsyncLifetime
{
    private const string Password = "first-password";

    private readonly CancellationTokenSource _stop = new();
    private readonly List<SshClient> _clients = new();
    private readonly DriverSettings _settings = new();
    private TestWorld _world = null!;
    private readonly TaskCompletionSource _loopDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Exception? _loopFailure;
    private GameServer _server = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        _settings.Server.TelnetEnabled = false;
        _settings.Server.Port = TestPlayer.FreePort();
        _settings.Ssh.Enabled = true;
        _settings.Ssh.Port = TestPlayer.FreePort();
        _settings.Ssh.HostKeyPath = Path.Combine(_world.Root, "hostkeys", "host.pem");
        _settings.Paths.PlayersDirectory = Path.Combine(_world.Root, "players");
        _settings.Paths.StartRoom = TestWorld.Hub;
        _settings.GameLoop.LoopDelayMs = 10;
        await new PlayerAccountService(_settings).CreateAccountAsync("tester", Password, "tester@example.com");

        _server = CreateServer(_settings);
        var server = _server;
        var loop = new Thread(() =>
        {
            try { GameLoopContext.Run(() => server.RunAsync(_stop.Token)); }
            catch (Exception ex) { _loopFailure = ex; }
            finally { _loopDone.SetResult(); }
        });
        loop.Start();
        await TestPlayer.WaitForPortAsync(_settings.Ssh.Port);
    }

    public async Task DisposeAsync()
    {
        // The server first, so that only one end closes the shells
        _stop.Cancel();

        // Waited for without blocking a thread: a blocked thread-pool thread slows a busy test run down,
        // and the server's shutdown needs pool threads too
        var stopped = await Task.WhenAny(_loopDone.Task, Task.Delay(TimeSpan.FromSeconds(60))) == _loopDone.Task;
        Assert.True(stopped, $"the server did not stop; it was at: {_server.Stage}");
        foreach (var client in _clients)
            client.Dispose();
        _world.Dispose();
        Assert.Null(_loopFailure);
    }

    [Fact]
    public async Task OnlySshAnswersWhenTelnetIsOff()
    {
        var player = LogIn(Password);
        await player.SendAfterAsync("The Test Hub", "look");
        await player.ExpectAsync("The Test Hub");

        using var telnet = new TcpClient();
        await Assert.ThrowsAnyAsync<SocketException>(() => telnet.ConnectAsync("127.0.0.1", _settings.Server.Port));
    }

    [Fact]
    public async Task APasswordChangedOverSshReplacesTheOldOne()
    {
        var player = LogIn(Password);
        await player.SendAfterAsync("The Test Hub", "password");
        await player.SendAfterAsync("Current password: ", Password);
        await player.SendAfterAsync("New password: ", "second-password");
        await player.SendAfterAsync("Repeat the new password: ", "second-password");
        await player.ExpectAsync("Password changed.");

        Client("second-password").Connect();
        Assert.Throws<SshAuthenticationException>(() => Client(Password).Connect());
    }

    [Fact]
    public async Task QuitOverSshClosesTheConnection()
    {
        var player = LogIn(Password);
        await player.SendAfterAsync("The Test Hub", "quit");

        await player.ExpectAsync("Goodbye!");
        await player.WaitForCloseAsync();
        Assert.Empty(_world.State.Sessions.GetAll());
    }

    private GameServer CreateServer(DriverSettings settings)
    {
        var persistence = new WorldStatePersistence(new JsonPersistenceProvider(Path.Combine(_world.Root, "world.json")));
        return new GameServer(_world.State, persistence, settings);
    }

    private SshClient Client(string password)
    {
        var client = new SshClient("127.0.0.1", _settings.Ssh.Port, "tester@example.com", password);
        client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(10);
        _clients.Add(client);
        return client;
    }

    private TestPlayer LogIn(string password)
    {
        var client = Client(password);
        client.Connect();
        return TestPlayer.Ssh(client.CreateShellStream("xterm", 100, 30, 0, 0, 1024));
    }
}
