using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using Xunit;

namespace JitRealm.Tests;

public sealed class OllamaLlmServiceTests
{
    [Theory]
    [InlineData("https://ollama.com", "", "env-key")]
    [InlineData("https://ollama.com", "configured", "configured")]
    [InlineData("http://localhost:11434", "", null)]
    [InlineData("http://ollama.com", "", null)]              // never over plain HTTP
    [InlineData("https://ollama.com.example.org", "", null)] // nor to look-alike hosts
    public void ResolveApiKey_SendsTheEnvironmentKeyOnlyToOllamaCloud(string url, string configured, string? expected)
    {
        var settings = new LlmSettings { OllamaUrl = url, ApiKey = configured };

        Assert.Equal(expected, OllamaLlmService.ResolveApiKey(settings, "env-key"));
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("false", false)]
    [InlineData("True", true)]
    [InlineData("Low", "low")]
    public void ParseThink_ReadsBooleansAndLevels(string value, object? expected)
    {
        Assert.Equal(expected, OllamaLlmService.ParseThink(value));
    }

    /// <summary>
    /// Answers every request after a delay, as a slow model would.
    /// </summary>
    private sealed class SlowHandler(TimeSpan delay) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(delay, cancellationToken);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("{\"message\":{\"role\":\"assistant\",\"content\":\"hello\"},\"embeddings\":[[0.5]]}")
            };
        }
    }

    private static OllamaLlmService Service(int timeoutMs, int storyTimeoutMs, TimeSpan delay) =>
        new(new LlmSettings { Enabled = true, EmbeddingModel = "m", TimeoutMs = timeoutMs, StoryTimeoutMs = storyTimeoutMs },
            new SlowHandler(delay));

    [Fact]
    public async Task AnNpcReplyThatTakesLongerThanTimeoutMsIsGivenUp()
    {
        using var service = Service(timeoutMs: 100, storyTimeoutMs: 5000, delay: TimeSpan.FromMilliseconds(1500));

        var started = DateTime.UtcNow;
        var reply = await service.CompleteAsync("system", "hi");

        Assert.Null(reply);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromMilliseconds(1000), "The call waited for the story limit.");
    }

    [Fact]
    public async Task StoryGenerationMayUseTheLongerStoryLimit()
    {
        using var service = Service(timeoutMs: 100, storyTimeoutMs: 5000, delay: TimeSpan.FromMilliseconds(400));

        Assert.Equal("hello", await service.CompleteAsync("system", "hi", LlmProfile.Story));
    }

    [Fact]
    public async Task AnEmbeddingThatTakesLongerThanTimeoutMsIsGivenUp()
    {
        using var service = Service(timeoutMs: 100, storyTimeoutMs: 5000, delay: TimeSpan.FromMilliseconds(1500));

        Assert.Null(await service.EmbedAsync("text"));
    }

    [Fact]
    public async Task AReplyInsideTheLimitIsReturned()
    {
        using var service = Service(timeoutMs: 3000, storyTimeoutMs: 5000, delay: TimeSpan.FromMilliseconds(50));

        Assert.Equal("hello", await service.CompleteAsync("system", "hi"));
    }

    [Fact]
    public async Task TheCallerCanStillCancel()
    {
        using var service = Service(timeoutMs: 5000, storyTimeoutMs: 5000, delay: TimeSpan.FromMilliseconds(3000));
        using var cts = new CancellationTokenSource(100);

        var started = DateTime.UtcNow;
        Assert.Null(await service.CompleteAsync("system", "hi", cts.Token));
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromMilliseconds(1500));
    }
}
