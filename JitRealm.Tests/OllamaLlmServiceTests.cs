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

    // A busy build machine can be seconds late, so no test depends on how long something takes:
    // a limit that should apply is short, one that should not is far longer than the test waits.
    private const int Short = 100;
    private const int Long = 600_000;
    private static readonly TimeSpan Never = Timeout.InfiniteTimeSpan;
    private static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(60);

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
        using var service = Service(timeoutMs: Short, storyTimeoutMs: Long, delay: Never);

        // Fails with a TimeoutException if the story limit is used
        Assert.Null(await service.CompleteAsync("system", "hi").WaitAsync(GiveUp));
    }

    [Fact]
    public async Task StoryGenerationMayUseTheLongerStoryLimit()
    {
        using var service = Service(timeoutMs: Short, storyTimeoutMs: Long, delay: TimeSpan.FromMilliseconds(Short * 4));

        Assert.Equal("hello", await service.CompleteAsync("system", "hi", LlmProfile.Story).WaitAsync(GiveUp));
    }

    [Fact]
    public async Task AnEmbeddingThatTakesLongerThanTimeoutMsIsGivenUp()
    {
        using var service = Service(timeoutMs: Short, storyTimeoutMs: Long, delay: Never);

        Assert.Null(await service.EmbedAsync("text").WaitAsync(GiveUp));
    }

    [Fact]
    public async Task AReplyInsideTheLimitIsReturned()
    {
        using var service = Service(timeoutMs: Long, storyTimeoutMs: Long, delay: TimeSpan.FromMilliseconds(50));

        Assert.Equal("hello", await service.CompleteAsync("system", "hi").WaitAsync(GiveUp));
    }

    [Fact]
    public async Task TheCallerCanStillCancel()
    {
        using var service = Service(timeoutMs: Long, storyTimeoutMs: Long, delay: Never);
        using var cts = new CancellationTokenSource(Short);

        Assert.Null(await service.CompleteAsync("system", "hi", cts.Token).WaitAsync(GiveUp));
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("false", "none")]
    [InlineData("True", null)]
    [InlineData("Low", "low")]
    public void ParseReasoningEffort_MapsThinkToTheOpenAiField(string value, string? expected)
    {
        Assert.Equal(expected, OllamaLlmService.ParseReasoningEffort(value));
    }

    /// <summary>
    /// Remembers what was sent and answers like an OpenAI-compatible server.
    /// </summary>
    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<(Uri Url, string Body, string? Auth)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!, await request.Content!.ReadAsStringAsync(cancellationToken),
                request.Headers.Authorization?.ToString()));
            var json = request.RequestUri!.AbsolutePath.EndsWith("/chat/completions")
                ? "{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"  *waves*  \"}}]}"
                : "{\"embeddings\":[[0.5]]}";
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(json) };
        }
    }

    private static LlmSettings OpenAi(string key = "") => new()
    {
        Enabled = true,
        Provider = "OpenAI",
        OpenAiUrl = "http://127.0.0.1:10100/inference/v1/",
        OpenAiApiKey = key,
        Model = "local-model",
        Think = "false",
        MaxTokens = 77,
        Temperature = 0.5,
        EmbeddingModel = "m"
    };

    [Fact]
    public async Task OpenAiProviderPostsToChatCompletionsWithReasoningOff()
    {
        var handler = new RecordingHandler();
        using var service = new OllamaLlmService(OpenAi(), handler);

        var reply = await service.CompleteAsync("be Tom", "hello").WaitAsync(GiveUp);

        Assert.Equal("*waves*", reply);
        var (url, body, auth) = Assert.Single(handler.Requests);
        Assert.Equal("http://127.0.0.1:10100/inference/v1/chat/completions", url.ToString());
        Assert.Null(auth);
        using var json = System.Text.Json.JsonDocument.Parse(body);
        var root = json.RootElement;
        Assert.Equal("local-model", root.GetProperty("model").GetString());
        Assert.Equal("none", root.GetProperty("reasoning_effort").GetString());
        Assert.Equal(77, root.GetProperty("max_tokens").GetInt32());
        Assert.False(root.GetProperty("stream").GetBoolean());
        var messages = root.GetProperty("messages");
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Equal("be Tom", messages[0].GetProperty("content").GetString());
        Assert.Equal("hello", messages[1].GetProperty("content").GetString());
        Assert.False(root.TryGetProperty("options", out _));
    }

    [Fact]
    public async Task OpenAiProviderSendsTheConfiguredKeyAsBearer()
    {
        var handler = new RecordingHandler();
        using var service = new OllamaLlmService(OpenAi("secret"), handler);

        await service.CompleteAsync("s", "u").WaitAsync(GiveUp);

        Assert.Equal("Bearer secret", Assert.Single(handler.Requests).Auth);
    }

    [Fact]
    public async Task OpenAiProviderStillEmbedsThroughOllama()
    {
        var handler = new RecordingHandler();
        using var service = new OllamaLlmService(OpenAi(), handler);

        var vector = await service.EmbedAsync("text").WaitAsync(GiveUp);

        Assert.Equal(new[] { 0.5f }, vector);
        Assert.Equal("http://localhost:11434/api/embed", Assert.Single(handler.Requests).Url.ToString());
    }

    [Fact]
    public async Task TheOllamaProviderStillUsesApiChat()
    {
        var handler = new RecordingHandler();
        using var service = new OllamaLlmService(new LlmSettings { Enabled = true }, handler);

        await service.CompleteAsync("s", "u").WaitAsync(GiveUp);

        Assert.Equal("http://localhost:11434/api/chat", Assert.Single(handler.Requests).Url.ToString());
    }
}
