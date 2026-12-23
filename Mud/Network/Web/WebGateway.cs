using System.Collections.Concurrent;
using System.Net;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network.Web;

/// <summary>
/// Kestrel in the server process: the built client, the login addresses and <c>/ws</c>. Requests are
/// served on pool threads and must not touch the world; that belongs to the game loop, which takes
/// new players from <see cref="TakePendingLogins"/>. Without <see cref="WebServices"/> only the client
/// and <c>/api/health</c> are served.
/// </summary>
public sealed class WebGateway : IAsyncDisposable
{
    private const string Placeholder =
        "<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><title>JitRealm</title>" +
        "<p>The web client has not been built.</p></html>";

    private readonly WebSettings _settings;
    private readonly string _version;
    private readonly WebServices? _services;
    private readonly ConcurrentDictionary<WebSession, Task> _connections = new();
    private readonly ConcurrentQueue<WebSession> _pendingLogins = new();
    private int _open;
    private int _sessionCounter;
    private volatile bool _stopping;
    private WebApplication? _app;

    public WebGateway(WebSettings settings, string version, WebServices? services = null)
    {
        _settings = settings;
        _version = version;
        _services = services;
    }

    public WebSessionStore Sessions { get; } = new();

    /// <summary>Browsers that have connected since last asked and are to be put into the world.</summary>
    public IReadOnlyList<WebSession> TakePendingLogins()
    {
        var taken = new List<WebSession>();
        while (_pendingLogins.TryDequeue(out var session))
        {
            if (session.IsConnected)
                taken.Add(session);
        }

        return taken;
    }

    /// <summary>Put a login back, for a later tick.</summary>
    public void Requeue(WebSession session) => _pendingLogins.Enqueue(session);

    /// <summary>The port listened on; differs from the settings when they ask for any free port (0).</summary>
    public int Port { get; private set; }

    public async Task StartAsync()
    {
        var address = TelnetServer.ParseBindAddress(_settings.BindAddress,
            warning => Log.For("Web").LogWarning("{Warning}", warning));
        var app = Build(address);

        // On the pool: started from the game loop, the server's continuations would come back to it
        await Task.Run(() => app.StartAsync());
        _app = app;

        var bound = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        Port = new Uri(bound.Replace("[::]", "localhost").Replace("0.0.0.0", "localhost")).Port;
        var tls = _settings.CertificatePath.Length > 0;
        Log.For("Web").LogInformation("Web server on {Scheme}://{Address}:{Port}", tls ? "https" : "http", address, Port);
        if (!tls && !IPAddress.IsLoopback(address))
            Log.For("Web").LogWarning("The web server is reachable from other machines and has no TLS; put a proxy in front of it.");
    }

    private WebApplication Build(IPAddress address)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions());
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            // Only logins are sent as requests, and they are small
            options.Limits.MaxRequestBodySize = 16 * 1024;
            options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);
            if (_settings.MaxConnections > 0)
                options.Limits.MaxConcurrentConnections = _settings.MaxConnections * 4;
            options.Listen(address, _settings.Port, listen =>
            {
                if (_settings.CertificatePath.Length > 0)
                    listen.UseHttps(DataPath.Resolve(_settings.CertificatePath), _settings.CertificatePassword);
            });
        });
        if (_settings.CertificatePath.Length > 0)
            builder.WebHost.UseKestrelHttpsConfiguration();
        // Ctrl+C belongs to the game server, which stops this one when the game loop ends
        builder.Services.AddSingleton<IHostLifetime, NoLifetime>();

        var app = builder.Build();
        var root = DataPath.ResolveWorld(_settings.StaticPath);
        var files = Directory.Exists(root) ? new PhysicalFileProvider(root) : null;

        if (_settings.BehindProxy && _settings.TrustedProxies.Count > 0)
        {
            var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
            forwarded.KnownProxies.Clear();
            forwarded.KnownIPNetworks.Clear();
            foreach (var proxy in _settings.TrustedProxies)
                forwarded.KnownProxies.Add(IPAddress.Parse(proxy));
            app.UseForwardedHeaders(forwarded);
        }

        var headers = new WebHeaders(files);
        app.Use(async (context, next) =>
        {
            headers.Apply(context);
            await next();
        });
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(25), KeepAliveTimeout = TimeSpan.FromSeconds(60) });
        if (files is not null)
        {
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
            app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
        }

        app.MapGet("/api/health", () => Results.Json(new { status = "ok", version = _version }));
        if (_services is not null)
        {
            var auth = new WebAuthEndpoints(_settings, _services, Sessions, IPAddress.IsLoopback(address), CloseLogin);
            auth.Map(app);
            app.Map("/ws", (RequestDelegate)(context => ConnectAsync(context, auth)));
        }
        app.Map("/api/{**path}", () => Results.NotFound());

        // Every other address is the client's to interpret
        app.MapFallback(async context =>
        {
            var index = files?.GetFileInfo("index.html");
            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers.CacheControl = "no-store";
            if (index is { Exists: true })
                await context.Response.SendFileAsync(index);
            else
                await context.Response.WriteAsync(Placeholder);
        });

        return app;
    }

    private async Task ConnectAsync(HttpContext context, WebAuthEndpoints auth)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        if (!WebAuthEndpoints.IsAllowedOrigin(context.Request, _settings))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (auth.CurrentLogin(context) is not { } login)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var open = Interlocked.Increment(ref _open);
        try
        {
            if (_stopping || (_settings.MaxConnections > 0 && open > _settings.MaxConnections))
            {
                Log.For("Web").LogWarning("Refused {Address}: too many connections", WebAuthEndpoints.RemoteAddress(context));
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return;
            }

            var subProtocol = context.WebSockets.WebSocketRequestedProtocols.Contains(WebProtocol.SubProtocol) ? WebProtocol.SubProtocol : null;
            using var socket = await context.WebSockets.AcceptWebSocketAsync(subProtocol);
            var connection = new WebConnection(socket);
            var session = new WebSession(connection, $"web-{Interlocked.Increment(ref _sessionCounter):D6}", login, WebAuthEndpoints.RemoteAddress(context));
            Log.For("Web").LogInformation("[{SessionId}] Connected as {Player}", session.SessionId, login.PlayerName);

            var served = connection.RunAsync();
            _connections[session] = served;
            _pendingLogins.Enqueue(session);
            try
            {
                if (_settings.LoginTimeoutSeconds > 0
                    && await Task.WhenAny(served, Task.Delay(TimeSpan.FromSeconds(_settings.LoginTimeoutSeconds))) != served
                    && session.PlayerId is null)
                {
                    session.Close(WebProtocol.CloseLoginTimeout, "Login timed out");
                }
                await served;
            }
            finally
            {
                _connections.TryRemove(session, out _);
                Log.For("Web").LogInformation("[{SessionId}] Disconnected", session.SessionId);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _open);
        }
    }

    // Logging out ends the connections that were opened with that login too
    private void CloseLogin(string key)
    {
        foreach (var session in _connections.Keys.Where(s => s.Login.Key == key))
            session.Close(WebProtocol.CloseNormal, "Logged out");
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not { } app)
            return;

        _app = null;
        _stopping = true;
        await Task.Run(async () =>
        {
            foreach (var session in _connections.Keys)
                session.Close(WebProtocol.CloseGoingAway, "The server is stopping");
            await Task.WhenAny(Task.WhenAll(_connections.Values), Task.Delay(TimeSpan.FromSeconds(2)));

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await app.StopAsync(timeout.Token);
            await app.DisposeAsync();
        });
    }

    private sealed class NoLifetime : IHostLifetime
    {
        public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
