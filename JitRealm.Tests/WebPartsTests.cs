using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network.Web;
using Xunit;

namespace JitRealm.Tests;

/// <summary>The parts of the web server that can be tried on their own.</summary>
public sealed class WebPartsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("jitrealm-web-parts").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void ATokenFindsItsLoginUntilItExpires()
    {
        var now = DateTimeOffset.UnixEpoch;
        var store = new WebSessionStore(() => now);

        var token = store.Create("Mats", "stamp", TimeSpan.FromHours(1));

        Assert.Equal(43, token.Length);
        Assert.Equal("Mats", store.Find(token)!.PlayerName);
        Assert.NotEqual(token, store.Find(token)!.Key);
        Assert.Null(store.Find(token + "x"));
        Assert.Null(store.Find(null));
        now += TimeSpan.FromHours(1);
        Assert.Null(store.Find(token));
        Assert.Equal(0, store.Count);
    }

    [Fact]
    public void AnAccountKeepsItsFiveNewestLogins()
    {
        var now = DateTimeOffset.UnixEpoch;
        var store = new WebSessionStore(() => now);

        var tokens = Enumerable.Range(0, 7).Select(_ =>
        {
            now += TimeSpan.FromSeconds(1);
            return store.Create("Mats", "stamp", TimeSpan.FromHours(1));
        }).ToList();
        var other = store.Create("Bob", "stamp", TimeSpan.FromHours(1));

        Assert.Equal(new[] { false, false, true, true, true, true, true }, tokens.Select(t => store.Find(t) is not null));
        Assert.NotNull(store.Find(other));
        store.Revoke(store.Find(other)!.Key);
        Assert.Null(store.Find(other));
    }

    [Fact]
    public async Task AClientThatStopsReadingIsDroppedWithoutHoldingTheSender()
    {
        using var socket = new StuckSocket();
        var connection = new WebConnection(socket);
        // On the pool, as the web server runs it: on the test's own threads, which are few, what the
        // connection waits for can be held up by other tests until the wait below gives up
        var served = Task.Run(connection.RunAsync);

        // One message is on its way and never arrives; the rest pile up behind it
        connection.Send(new OutputMessage("first"));
        await socket.Sending.WaitAsync(TimeSpan.FromSeconds(10));
        for (var i = 0; i <= WebConnection.MaxQueuedOutput; i++)
            connection.Send(new OutputMessage("line"));

        Assert.False(connection.IsOpen);
        await served.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(socket.Aborted);
    }

    [Fact]
    public async Task PagesComeWithAPolicyThatAllowsOnlyTheirOwnScript()
    {
        File.WriteAllText(Path.Combine(_root, "index.html"), "<p>x</p><script>\r\nstart();\r\n</script><script src=\"a.js\"></script>");
        await using var gateway = new WebGateway(new WebSettings { Port = 0, StaticPath = _root }, "1");
        await gateway.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{gateway.Port}") };

        var response = await client.GetAsync("/play");

        var policy = response.Headers.GetValues("Content-Security-Policy").Single();
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes("\nstart();\n")));
        Assert.Contains($"script-src 'self' 'sha256-{hash}';", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.DoesNotContain("'unsafe-inline'", policy);
        Assert.DoesNotContain("'unsafe-eval'", policy);
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
        // A file whose name stays when it changes is asked about each time
        Assert.True((await client.GetAsync("/index.html")).Headers.CacheControl!.NoCache);
    }

    [Fact]
    public async Task WithACertificateTheServerSpeaksTls()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var path = Path.Combine(_root, "test.pfx");
        File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, "pw"));

        await using var gateway = new WebGateway(
            new WebSettings { Port = 0, StaticPath = _root, CertificatePath = path, CertificatePassword = "pw" }, "1");
        await gateway.StartAsync();
        using var client = new HttpClient(new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true });

        var response = await client.GetAsync($"https://127.0.0.1:{gateway.Port}/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public void WebSettingsThatCannotWorkAreNamed()
    {
        var settings = new DriverSettings();
        Assert.Empty(settings.Validate());

        settings.Web.SessionHours = 0;
        settings.Web.MaxConnections = -1;
        settings.Web.TrustedProxies.Add("proxy.local");

        var errors = string.Join(" ", settings.Validate());
        Assert.Contains("Web.SessionHours", errors);
        Assert.Contains("Web.MaxConnections", errors);
        Assert.Contains("Web.TrustedProxies", errors);
    }

    /// <summary>A socket whose other end neither reads nor writes.</summary>
    private sealed class StuckSocket : WebSocket
    {
        private readonly TaskCompletionSource _sending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task Sending => _sending.Task;
        public bool Aborted { get; private set; }
        public override WebSocketCloseStatus? CloseStatus => null;
        public override string? CloseStatusDescription => null;
        public override WebSocketState State => Aborted ? WebSocketState.Aborted : WebSocketState.Open;
        public override string? SubProtocol => null;
        public override void Abort() => Aborted = true;
        public override void Dispose() { }
        public override Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) => Task.CompletedTask;
        public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken) => Task.CompletedTask;
        public override Task SendAsync(ArraySegment<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
        {
            _sending.TrySetResult();
            return Task.Delay(Timeout.Infinite, cancellationToken);
        }

        // The connection sends memory, not segments
        public override ValueTask SendAsync(ReadOnlyMemory<byte> buffer, WebSocketMessageType messageType, bool endOfMessage, CancellationToken cancellationToken)
        {
            _sending.TrySetResult();
            return new ValueTask(Task.Delay(Timeout.Infinite, cancellationToken));
        }

        public override async Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException();
        }
    }
}
