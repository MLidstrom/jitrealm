using System.Net;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Network.Web;

/// <summary>
/// Kestrel in the server process: the built client and <c>/api/health</c>. Requests are served on
/// pool threads and must not touch the world; that belongs to the game loop.
/// </summary>
public sealed class WebGateway : IAsyncDisposable
{
    private const string Placeholder =
        "<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><title>JitRealm</title>" +
        "<p>The web client has not been built.</p></html>";

    private readonly WebSettings _settings;
    private readonly string _version;
    private WebApplication? _app;

    public WebGateway(WebSettings settings, string version)
    {
        _settings = settings;
        _version = version;
    }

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
        Log.For("Web").LogInformation("Web server on http://{Address}:{Port}", address, Port);
        if (!IPAddress.IsLoopback(address))
            Log.For("Web").LogWarning("The web server is reachable from other machines and has no TLS; put a proxy in front of it.");
    }

    private WebApplication Build(IPAddress address)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions());
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.AddServerHeader = false;
            options.Listen(address, _settings.Port);
        });
        // Ctrl+C belongs to the game server, which stops this one when the game loop ends
        builder.Services.AddSingleton<IHostLifetime, NoLifetime>();

        var app = builder.Build();
        var root = DataPath.ResolveWorld(_settings.StaticPath);
        var files = Directory.Exists(root) ? new PhysicalFileProvider(root) : null;

        app.Use(async (context, next) =>
        {
            context.Response.Headers.XContentTypeOptions = "nosniff";
            await next();
        });
        if (files is not null)
        {
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
            app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
        }

        app.MapGet("/api/health", () => Results.Json(new { status = "ok", version = _version }));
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

    public async ValueTask DisposeAsync()
    {
        if (_app is not { } app)
            return;

        _app = null;
        await Task.Run(async () =>
        {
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
