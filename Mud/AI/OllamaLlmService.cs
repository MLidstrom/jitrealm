using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using JitRealm.Mud.Configuration;
using JitRealm.Mud.Diagnostics;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.AI;

/// <summary>
/// LLM service implementation using the Ollama API, with local or cloud models.
/// With <c>Llm.Provider = "openai"</c> chat goes to an OpenAI-compatible server instead (llama.cpp,
/// Magnitude and the like); embeddings always go to Ollama.
/// </summary>
public sealed class OllamaLlmService : ILlmService, IDisposable
{
    private readonly LlmSettings _settings;
    private readonly HttpClient _httpClient;
    private readonly HttpClient? _chatClient;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly LlmRequestGate _npcGate;

    public OllamaLlmService(LlmSettings settings) : this(settings, null)
    {
    }

    /// <summary>
    /// For tests: lets the HTTP traffic be replaced.
    /// </summary>
    internal OllamaLlmService(LlmSettings settings, HttpMessageHandler? handler)
    {
        _settings = settings;
        _npcGate = new LlmRequestGate(settings.MaxConcurrentRequests, settings.MaxQueuedRequests);
        _httpClient = handler is null ? new HttpClient() : new HttpClient(handler);
        _httpClient.BaseAddress = new Uri(settings.OllamaUrl);

        // Each request sets its own limit (see WithTimeout): NPC replies and embeddings use
        // TimeoutMs, story generation uses StoryTimeoutMs.
        _httpClient.Timeout = Timeout.InfiniteTimeSpan;

        var apiKey = ResolveApiKey(settings, Environment.GetEnvironmentVariable("OLLAMA_API_KEY"));
        if (apiKey is not null)
        {
            _httpClient.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);
        }

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        if (UsesOpenAiChat(settings))
        {
            // A trailing slash keeps "chat/completions" relative to the whole base path
            var baseUrl = settings.OpenAiUrl.TrimEnd('/') + "/";
            _chatClient = handler is null ? new HttpClient() : new HttpClient(handler);
            _chatClient.BaseAddress = new Uri(baseUrl);
            _chatClient.Timeout = Timeout.InfiniteTimeSpan;
            if (!string.IsNullOrWhiteSpace(settings.OpenAiApiKey))
            {
                _chatClient.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", settings.OpenAiApiKey);
            }
        }
    }

    internal static bool UsesOpenAiChat(LlmSettings settings) =>
        string.Equals(settings.Provider?.Trim(), "openai", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The "reasoning_effort" request field for an OpenAI-compatible server, from the same
    /// setting as Ollama's "think": false means "none", true leaves the model's default,
    /// a level such as "low" is passed on, and empty leaves the field out.
    /// </summary>
    internal static string? ParseReasoningEffort(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        if (bool.TryParse(value, out var enabled))
            return enabled ? null : "none";

        return value.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// The configured key, or else OLLAMA_API_KEY when talking directly to ollama.com.
    /// A local Ollama handles the cloud sign-in itself, and other servers must not receive the key.
    /// </summary>
    internal static string? ResolveApiKey(LlmSettings settings, string? environmentKey)
    {
        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
            return settings.ApiKey;

        var url = new Uri(settings.OllamaUrl);
        var isOllamaCloud = url.Scheme == Uri.UriSchemeHttps && url.Host.Equals("ollama.com", StringComparison.OrdinalIgnoreCase);
        return isOllamaCloud && !string.IsNullOrWhiteSpace(environmentKey) ? environmentKey : null;
    }

    /// <summary>
    /// The "think" request field: a boolean, a level such as "low", or null to leave it out.
    /// </summary>
    internal static object? ParseThink(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return bool.TryParse(value, out var enabled) ? enabled : value.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// A token that is cancelled by the caller or after <paramref name="milliseconds"/>, whichever comes first.
    /// A limit of zero or less means no limit.
    /// </summary>
    private static CancellationTokenSource WithTimeout(CancellationToken cancellationToken, int milliseconds)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (milliseconds > 0)
            source.CancelAfter(milliseconds);
        return source;
    }

    public bool IsEnabled => _settings.Enabled;

    public bool IsEmbeddingEnabled => _settings.Enabled && !string.IsNullOrWhiteSpace(_settings.EmbeddingModel);

    public async Task<string?> CompleteAsync(
        string systemPrompt,
        string userMessage,
        CancellationToken cancellationToken = default)
    {
        var messages = new List<(string role, string content)>
        {
            ("user", userMessage)
        };
        return await CompleteWithHistoryAsync(systemPrompt, messages, cancellationToken);
    }

    public async Task<string?> CompleteAsync(
        string systemPrompt,
        string userMessage,
        LlmProfile profile,
        CancellationToken cancellationToken = default)
    {
        var messages = new List<(string role, string content)>
        {
            ("user", userMessage)
        };
        return await CompleteWithHistoryAsync(systemPrompt, messages, profile, cancellationToken);
    }

    public async Task<string?> CompleteWithHistoryAsync(
        string systemPrompt,
        IReadOnlyList<(string role, string content)> messages,
        CancellationToken cancellationToken = default)
    {
        return await CompleteWithHistoryAsync(systemPrompt, messages, LlmProfile.Npc, cancellationToken);
    }

    public async Task<string?> CompleteWithHistoryAsync(
        string systemPrompt,
        IReadOnlyList<(string role, string content)> messages,
        LlmProfile profile,
        CancellationToken cancellationToken = default)
    {
        if (!_settings.Enabled)
        {
            return null;
        }

        // Waiting for a turn does not count towards the request's time limit
        var gated = profile == LlmProfile.Npc;
        if (gated && !await _npcGate.EnterAsync())
        {
            Log.For("Llm").LogWarning("Too many requests waiting; one was dropped");
            return null;
        }

        var (model, temperature, maxTokens, think) = profile switch
        {
            LlmProfile.Story => (
                string.IsNullOrWhiteSpace(_settings.StoryModel) ? _settings.Model : _settings.StoryModel,
                _settings.StoryTemperature,
                _settings.StoryMaxTokens,
                _settings.StoryThink),
            LlmProfile.Summary => (
                string.IsNullOrWhiteSpace(_settings.StoryModel) ? _settings.Model : _settings.StoryModel,
                0.2,
                400,
                _settings.StoryThink),
            _ => (_settings.Model, _settings.Temperature, _settings.MaxTokens, _settings.Think)
        };

        using var limit = WithTimeout(
            cancellationToken,
            profile == LlmProfile.Npc ? _settings.TimeoutMs : _settings.StoryTimeoutMs);
        cancellationToken = limit.Token;

        try
        {
            if (_chatClient is not null)
            {
                return await CompleteOpenAiAsync(model, temperature, maxTokens, think, systemPrompt, messages, cancellationToken);
            }

            var request = new OllamaChatRequest
            {
                Model = model,
                Stream = false,
                Think = ParseThink(think),
                Options = new OllamaOptions
                {
                    Temperature = temperature,
                    NumPredict = maxTokens
                },
                Messages = BuildMessages(systemPrompt, messages)
            };

            var response = await _httpClient.PostAsJsonAsync(
                "/api/chat",
                request,
                _jsonOptions,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(cancellationToken);
                Log.For("Llm").LogError("Ollama error: {StatusCode} - {Error}", response.StatusCode, error);
                return null;
            }

            var result = await response.Content.ReadFromJsonAsync<OllamaChatResponse>(
                _jsonOptions,
                cancellationToken);

            // Try message.content first, then fall back to response field
            var content = result?.Message?.Content ?? result?.Response;
            return content?.Trim();
        }
        catch (TaskCanceledException)
        {
            Log.For("Llm").LogWarning("Request timed out");
            return null;
        }
        catch (HttpRequestException ex)
        {
            Log.For("Llm").LogError(ex, "Connection error");
            return null;
        }
        catch (Exception ex)
        {
            Log.For("Llm").LogError(ex, "Request failed");
            return null;
        }
        finally
        {
            if (gated)
                _npcGate.Leave();
        }
    }

    private async Task<string?> CompleteOpenAiAsync(
        string model,
        double temperature,
        int maxTokens,
        string? think,
        string systemPrompt,
        IReadOnlyList<(string role, string content)> messages,
        CancellationToken cancellationToken)
    {
        var request = new OpenAiChatRequest
        {
            Model = model,
            Stream = false,
            Temperature = temperature,
            MaxTokens = maxTokens,
            ReasoningEffort = ParseReasoningEffort(think),
            Messages = BuildMessages(systemPrompt, messages)
        };

        var response = await _chatClient!.PostAsJsonAsync(
            "chat/completions",
            request,
            _jsonOptions,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
            Log.For("Llm").LogError("OpenAI-compatible server error: {StatusCode} - {Error}", response.StatusCode, error);
            return null;
        }

        var result = await response.Content.ReadFromJsonAsync<OpenAiChatResponse>(
            _jsonOptions,
            cancellationToken);

        return result?.Choices?.FirstOrDefault()?.Message?.Content?.Trim();
    }

    private static List<OllamaMessage> BuildMessages(
        string systemPrompt,
        IReadOnlyList<(string role, string content)> messages)
    {
        var result = new List<OllamaMessage>
        {
            new() { Role = "system", Content = systemPrompt }
        };

        foreach (var (role, content) in messages)
        {
            result.Add(new OllamaMessage { Role = role, Content = content });
        }

        return result;
    }

    public async Task<float[]?> EmbedAsync(string text, CancellationToken cancellationToken = default)
    {
        if (!IsEmbeddingEnabled)
        {
            return null;
        }

        using var limit = WithTimeout(cancellationToken, _settings.TimeoutMs);
        cancellationToken = limit.Token;

        try
        {
            var request = new OllamaEmbedRequest
            {
                Model = _settings.EmbeddingModel,
                Input = text
            };

            var response = await _httpClient.PostAsJsonAsync(
                "/api/embed",
                request,
                _jsonOptions,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(cancellationToken);
                Log.For("Llm").LogError("Ollama embed error: {StatusCode} - {Error}", response.StatusCode, error);
                return null;
            }

            var result = await response.Content.ReadFromJsonAsync<OllamaEmbedResponse>(
                _jsonOptions,
                cancellationToken);

            // Ollama returns embeddings as array of arrays (for batch support)
            // We only send one input, so take the first embedding
            if (result?.Embeddings is { Count: > 0 })
            {
                return result.Embeddings[0];
            }

            return null;
        }
        catch (TaskCanceledException)
        {
            Log.For("Llm").LogWarning("Embed request timed out");
            return null;
        }
        catch (HttpRequestException ex)
        {
            Log.For("Llm").LogError(ex, "Embed connection error");
            return null;
        }
        catch (Exception ex)
        {
            Log.For("Llm").LogError(ex, "Embed request failed");
            return null;
        }
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _chatClient?.Dispose();
    }

    // Ollama API request/response types
    private sealed class OllamaChatRequest
    {
        public required string Model { get; set; }
        public bool Stream { get; set; }
        public object? Think { get; set; }
        public OllamaOptions? Options { get; set; }
        public required List<OllamaMessage> Messages { get; set; }
    }

    private sealed class OllamaOptions
    {
        public double Temperature { get; set; }
        public int NumPredict { get; set; }
    }

    private sealed class OllamaMessage
    {
        public string? Role { get; set; }
        public string? Content { get; set; }
    }

    private sealed class OpenAiChatRequest
    {
        public required string Model { get; set; }
        public bool Stream { get; set; }
        public double Temperature { get; set; }
        public int MaxTokens { get; set; }
        public string? ReasoningEffort { get; set; }
        public required List<OllamaMessage> Messages { get; set; }
    }

    private sealed class OpenAiChatResponse
    {
        public List<OpenAiChoice>? Choices { get; set; }
    }

    private sealed class OpenAiChoice
    {
        public OllamaMessage? Message { get; set; }
    }

    private sealed class OllamaChatResponse
    {
        public OllamaMessage? Message { get; set; }
        public bool Done { get; set; }
        // Some models/APIs return response directly instead of message.content
        public string? Response { get; set; }
    }

    private sealed class OllamaEmbedRequest
    {
        public required string Model { get; set; }
        public required string Input { get; set; }
    }

    private sealed class OllamaEmbedResponse
    {
        public List<float[]>? Embeddings { get; set; }
    }
}
