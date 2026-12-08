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
}
