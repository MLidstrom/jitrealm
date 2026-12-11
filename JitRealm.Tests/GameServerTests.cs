using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using JitRealm.Mud;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network;
using JitRealm.Mud.Persistence;
using Xunit;

namespace JitRealm.Tests;

/// <summary>
/// A real server on a free port, used as a player would over telnet.
/// </summary>
public sealed class GameServerTests : IAsyncLifetime
{
    private readonly CancellationTokenSource _stop = new();
    private TestWorld _world = null!;
    private GameServer _server = null!;
    private Task _running = null!;

    public async Task InitializeAsync()
    {
        _world = await TestWorld.CreateAsync();
        var settings = new DriverSettings();
        settings.Server.Port = 0;
        settings.Paths.PlayersDirectory = Path.Combine(_world.Root, "players");
        settings.Paths.StartRoom = TestWorld.Hub;
        settings.GameLoop.LoopDelayMs = 10;

        var persistence = new WorldStatePersistence(new JsonPersistenceProvider(Path.Combine(_world.Root, "world.json")));
        _server = new GameServer(_world.State, persistence, settings);
        _running = _server.RunAsync(_stop.Token);
    }

    public async Task DisposeAsync()
    {
        _stop.Cancel();
        await _running;
        _world.Dispose();
    }

    [Fact]
    public async Task APlayerKeepsWhatTheyCarryUntilTheNextLogin()
    {
        using (var player = await CreatePlayerWithBreadAsync())
        {
            await player.SendAfterAsync("You pick up", "quit");
            await player.WaitForCloseAsync();
        }

        await AssertStillCarriedAsync();
    }

    [Fact]
    public async Task ALostConnectionSavesThePlayerAndFreesTheName()
    {
        using (var player = await CreatePlayerWithBreadAsync())
        {
            await player.ExpectAsync("You pick up");
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (_world.State.Sessions.GetAll().Any())
            await Task.Delay(10, timeout.Token);

        await AssertStillCarriedAsync();
    }

    [Fact]
    public async Task ALostConnectionIsClosedOnTheServerSideToo()
    {
        using var player = await CreatePlayerWithBreadAsync();
        await player.ExpectAsync("You pick up");

        player.StopSending();

        // Closed by the server, not whenever the socket happens to be collected
        await player.WaitForCloseAsync().WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task StoppingTheServerSavesThePlayersWhoAreIn()
    {
        using var player = await CreatePlayerWithBreadAsync();
        await player.ExpectAsync("You pick up");

        _stop.Cancel();
        await _running;

        var account = File.ReadAllText(Directory.GetFiles(_world.Root, "tester.json", SearchOption.AllDirectories).Single());
        Assert.Contains("Items/bread_loaf.cs", account);
    }

    private async Task<TelnetPlayer> CreatePlayerWithBreadAsync()
    {
        await _world.SpawnAsync("Items/bread_loaf.cs", TestWorld.Hub);

        var player = await TelnetPlayer.ConnectAsync(_server.Port);
        await player.SendAfterAsync("(C)reate new player?", "c");
        await player.SendAfterAsync("Enter player name:", "Tester");
        await player.SendAfterAsync("Enter password:", "secret-pw");
        await player.SendAfterAsync("Confirm password:", "secret-pw");
        await player.SendAfterAsync("The Test Hub", "look");
        await player.SendAfterAsync("The Test Hub", "get bread");
        return player;
    }

    /// <summary>The starting money and the bread, in the amounts they had.</summary>
    private async Task AssertStillCarriedAsync()
    {
        using var player = await TelnetPlayer.ConnectAsync(_server.Port);
        await player.SendAfterAsync("(C)reate new player?", "l");
        await player.SendAfterAsync("Enter player name:", "Tester");
        await player.SendAfterAsync("Enter password:", "secret-pw");
        await player.SendAfterAsync("The Test Hub", "inventory");
        await player.ExpectAsync("You are carrying:");
        var carried = await player.ReadUntilAsync("Total weight");

        Assert.Contains("10 gold coins", carried);
        Assert.Contains("50 silver coins", carried);
        Assert.Contains("bread", carried);
    }

    /// <summary>
    /// Waits for text rather than for time, so a slow machine only makes the test slower.
    /// </summary>
    private sealed class TelnetPlayer : IDisposable
    {
        private static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(60);
        private static readonly Regex Ansi = new("\x1B\\[[0-9;?]*[A-Za-z]");

        private readonly TcpClient _client;
        private readonly StringBuilder _received = new();
        private int _read;

        private readonly NetworkStream _stream;

        private TelnetPlayer(TcpClient client)
        {
            _client = client;
            _stream = client.GetStream();
        }

        public static async Task<TelnetPlayer> ConnectAsync(int port)
        {
            var client = new TcpClient();
            await client.ConnectAsync("127.0.0.1", port);
            return new TelnetPlayer(client);
        }

        /// <summary>Wait until the text appears after what has been seen before, then type a line.</summary>
        public async Task SendAfterAsync(string text, string line)
        {
            await ExpectAsync(text);
            await _stream.WriteAsync(Encoding.UTF8.GetBytes(line + "\r\n"));
        }

        public async Task ExpectAsync(string text)
        {
            int at;
            while ((at = Ansi.Replace(_received.ToString(), "").IndexOf(text, _read, StringComparison.Ordinal)) < 0)
            {
                if (!await ReceiveAsync())
                    Assert.Fail($"Disconnected while waiting for '{text}'. Received:\n{_received}");
            }

            _read = at + text.Length;
        }

        /// <summary>The text from what has been seen before up to the next occurrence.</summary>
        public async Task<string> ReadUntilAsync(string text)
        {
            var from = _read;
            await ExpectAsync(text);
            return Ansi.Replace(_received.ToString(), "")[from.._read];
        }

        /// <summary>End our half of the connection, but keep listening.</summary>
        public void StopSending() => _client.Client.Shutdown(SocketShutdown.Send);

        public async Task WaitForCloseAsync()
        {
            while (await ReceiveAsync()) { }
        }

        private async Task<bool> ReceiveAsync()
        {
            var buffer = new byte[4096];
            using var timeout = new CancellationTokenSource(GiveUp);
            try
            {
                var count = await _stream.ReadAsync(buffer, timeout.Token);
                _received.Append(Encoding.UTF8.GetString(buffer, 0, count));
                return count > 0;
            }
            catch (OperationCanceledException)
            {
                throw new TimeoutException($"Nothing more from the server. Received:\n{_received}");
            }
            catch (IOException)
            {
                return false;
            }
        }

        public void Dispose() => _client.Dispose();
    }
}
