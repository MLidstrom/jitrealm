using JitRealm.Mud.Configuration;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace JitRealm.Tests;

public sealed class DriverConfigurationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "jitrealm-config-" + Guid.NewGuid().ToString("N"));

    public DriverConfigurationTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private LlmSettings Load()
    {
        var settings = new DriverSettings();
        DriverConfiguration.Build(_dir).Bind(settings);
        return settings.Llm;
    }

    [Fact]
    public void WithoutALocalFileAppsettingsDecides()
    {
        File.WriteAllText(Path.Combine(_dir, "appsettings.json"), "{\"Llm\":{\"Provider\":\"ollama\",\"Model\":\"cloud\"}}");

        var llm = Load();

        Assert.Equal("ollama", llm.Provider);
        Assert.Equal("cloud", llm.Model);
    }

    [Fact]
    public void ALocalFileOverridesOnlyWhatItNames()
    {
        File.WriteAllText(Path.Combine(_dir, "appsettings.json"),
            "{\"Llm\":{\"Provider\":\"ollama\",\"Model\":\"cloud\",\"MaxTokens\":99}}");
        File.WriteAllText(Path.Combine(_dir, "appsettings.local.json"),
            "{\"Llm\":{\"Provider\":\"openai\",\"Model\":\"local\",\"Think\":\"false\"}}");

        var llm = Load();

        Assert.Equal("openai", llm.Provider);
        Assert.Equal("local", llm.Model);
        Assert.Equal("false", llm.Think);
        Assert.Equal(99, llm.MaxTokens);
    }
}
