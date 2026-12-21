using System.Net;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Network.Web;
using Xunit;

namespace JitRealm.Tests;

/// <summary>The web server: the built client, the health address and nothing else from the disk.</summary>
public sealed class WebGatewayTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("jitrealm-web").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private async Task<(WebGateway Gateway, HttpClient Client)> StartAsync(string? staticPath = null)
    {
        var gateway = new WebGateway(new WebSettings { Port = 0, StaticPath = staticPath ?? _root }, "1.2.3");
        await gateway.StartAsync();
        return (gateway, new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{gateway.Port}") });
    }

    [Fact]
    public async Task HealthAnswersWithTheVersion()
    {
        var (gateway, client) = await StartAsync();
        await using var _ = gateway;

        Assert.Equal("{\"status\":\"ok\",\"version\":\"1.2.3\"}", await client.GetStringAsync("/api/health"));
    }

    [Fact]
    public async Task TheBuiltClientIsServedAndAnyOtherPageGivesItsIndex()
    {
        File.WriteAllText(Path.Combine(_root, "index.html"), "<p>client</p>");
        File.WriteAllText(Path.Combine(_root, "app.js"), "let a;");
        var (gateway, client) = await StartAsync();
        await using var _ = gateway;

        Assert.Equal("<p>client</p>", await client.GetStringAsync("/"));
        Assert.Equal("let a;", await client.GetStringAsync("/app.js"));
        Assert.Equal("<p>client</p>", await client.GetStringAsync("/play"));
    }

    [Fact]
    public async Task WithoutABuiltClientThePageSaysSo()
    {
        var (gateway, client) = await StartAsync(Path.Combine(_root, "missing"));
        await using var _ = gateway;

        Assert.Contains("has not been built", await client.GetStringAsync("/"));
    }

    [Theory]
    [InlineData("/.env")]
    [InlineData("/%2e%2e/appsettings.json")]
    public async Task HiddenFilesAndFilesOutsideAreNotServed(string path)
    {
        var secret = "PASSWORD=do-not-serve";
        File.WriteAllText(Path.Combine(_root, ".env"), secret);
        var (gateway, client) = await StartAsync();
        await using var _ = gateway;

        var response = await client.GetAsync(path);

        Assert.DoesNotContain(secret, await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain("ConnectionString", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AnUnknownApiAddressIsNotFound()
    {
        var (gateway, client) = await StartAsync();
        await using var _ = gateway;

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/nothing")).StatusCode);
    }

    [Fact]
    public void TheCommandLineTurnsTheWebServerOn()
    {
        var settings = new DriverSettings();

        CommandLineOptions.Apply(["--web", "--web-port", "9090"], settings, _ => { });

        Assert.True(settings.Web.Enabled);
        Assert.Equal(9090, settings.Web.Port);
        Assert.Empty(settings.Validate());
    }
}
