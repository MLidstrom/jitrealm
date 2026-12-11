using JitRealm.Mud.AI;
using JitRealm.Mud.Configuration;
using Xunit;

namespace JitRealm.Tests;

public sealed class MemoryEmbedderTests
{
    /// <summary>A model whose embeddings have three numbers.</summary>
    private static MemoryEmbedder Embedder(int expected) =>
        new(new OllamaLlmService(new LlmSettings { Enabled = true, EmbeddingModel = "m" }, new ThreeNumbers()), expected);

    private sealed class ThreeNumbers : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("{\"embeddings\":[[0.1,0.2,0.3]]}")
            });
    }

    [Fact]
    public async Task AnEmbeddingOfTheRightSizeIsUsed()
    {
        Assert.Equal(3, (await Embedder(3).EmbedAsync("text"))!.ToArray().Length);
    }

    [Fact]
    public async Task AnEmbeddingOfAnotherSizeIsLeftOut()
    {
        Assert.Null(await Embedder(1024).EmbedAsync("text"));
    }
}
