using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Configuration;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace OverlayUtility.Infrastructure.Services;

public sealed class OpenAiAssistantService : IAiAssistantService
{
    public const string HttpClientName = "OverlayUtility.OpenAi";

    private const string ApiKeyEnvironmentVariable = "OPENAI_API_KEY";
    private const string ModelEnvironmentVariable = "OVERLAYUTILITY_OPENAI_MODEL";
    private const string BaseUrlEnvironmentVariable = "OVERLAYUTILITY_OPENAI_BASE_URL";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<OpenAiAssistantService> _logger;
    private readonly IOptionsMonitor<OpenAiOptions> _options;
    private readonly TimeProvider _timeProvider;

    public OpenAiAssistantService(
        IHttpClientFactory httpClientFactory,
        TimeProvider timeProvider,
        IOptionsMonitor<OpenAiOptions> options,
        ILogger<OpenAiAssistantService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider;
        _options = options;
        _logger = logger;
    }

    public AiAssistantStatusSnapshot GetStatus()
    {
        var model = ResolveModel(null);
        return string.IsNullOrWhiteSpace(GetApiKey())
            ? new AiAssistantStatusSnapshot(
                IsConfigured: false,
                Model: model,
                PrimaryText: "API key needed",
                SecondaryText: $"Set {ApiKeyEnvironmentVariable} to use {model}.")
            : new AiAssistantStatusSnapshot(
                IsConfigured: true,
                Model: model,
                PrimaryText: "Ask AI",
                SecondaryText: $"{model} with optional web search");
    }

    private Uri ResolveBaseUrl()
    {
        // Env var overrides appsettings; appsettings has the checked-in default.
        var envOverride = Environment.GetEnvironmentVariable(BaseUrlEnvironmentVariable);
        var baseUrl = !string.IsNullOrWhiteSpace(envOverride) ? envOverride : _options.CurrentValue.BaseUrl;
        return new Uri(baseUrl, UriKind.Absolute);
    }

    public async Task<AiAssistantResponse> SendAsync(AiAssistantRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var apiKey = GetApiKey();
        var model = ResolveModel(request.Model);

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new AiAssistantResponse(
                Success: false,
                Content: string.Empty,
                Model: model,
                ReceivedAtUtc: _timeProvider.GetUtcNow(),
                ErrorMessage: $"Environment variable {ApiKeyEnvironmentVariable} is not set.");
        }

        // Resolve a fresh HttpClient per request so the factory's handler rotation applies.
        // BaseAddress is set here at use-time (not during DI composition) so it picks up
        // runtime configuration changes and never leaks into DI container logs.
        var httpClient = _httpClientFactory.CreateClient(HttpClientName);
        httpClient.BaseAddress = ResolveBaseUrl();

        var payload = BuildPayload(request, model);
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "responses")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        try
        {
            using var response = await httpClient.SendAsync(httpRequest, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return new AiAssistantResponse(
                    Success: false,
                    Content: string.Empty,
                    Model: model,
                    ReceivedAtUtc: _timeProvider.GetUtcNow(),
                    ErrorMessage: ExtractApiError(content) ?? $"OpenAI request failed with status {(int)response.StatusCode}.");
            }

            var responseText = ExtractOutputText(content);
            if (string.IsNullOrWhiteSpace(responseText))
            {
                _logger.LogWarning("OpenAI response completed without extractable output text.");
                return new AiAssistantResponse(
                    Success: false,
                    Content: string.Empty,
                    Model: model,
                    ReceivedAtUtc: _timeProvider.GetUtcNow(),
                    ErrorMessage: "The AI response completed without any text output.");
            }

            return new AiAssistantResponse(
                Success: true,
                Content: responseText.Trim(),
                Model: ExtractModel(content) ?? model,
                ReceivedAtUtc: _timeProvider.GetUtcNow());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        // Narrow to the expected network/parse error families. Anything outside this list
        // (NRE, argument exceptions, etc.) indicates a bug in our request construction or
        // response parsing and should propagate instead of being swallowed as a generic
        // "failed" response.
        catch (Exception ex) when (ex is HttpRequestException
            or TaskCanceledException
            or JsonException
            or NotSupportedException
            or InvalidOperationException)
        {
            _logger.LogWarning(ex, "OpenAI assistant request failed.");
            return new AiAssistantResponse(
                Success: false,
                Content: string.Empty,
                Model: model,
                ReceivedAtUtc: _timeProvider.GetUtcNow(),
                ErrorMessage: ex.Message);
        }
    }

    private static string? GetApiKey()
    {
        return Environment.GetEnvironmentVariable(ApiKeyEnvironmentVariable);
    }

    private string ResolveModel(string? overrideModel)
    {
        if (!string.IsNullOrWhiteSpace(overrideModel))
        {
            return overrideModel.Trim();
        }

        // Env var overrides appsettings; appsettings has the checked-in default.
        var envOverride = Environment.GetEnvironmentVariable(ModelEnvironmentVariable)?.Trim();
        return !string.IsNullOrWhiteSpace(envOverride) ? envOverride : _options.CurrentValue.Model;
    }

    private static string BuildPayload(AiAssistantRequest request, string model)
    {
        var messages = request.Messages
            .Where(message => !string.IsNullOrWhiteSpace(message.Content))
            .Select(
                message => new
                {
                    role = message.Role switch
                    {
                        AiChatRole.System => "system",
                        AiChatRole.Assistant => "assistant",
                        _ => "user",
                    },
                    content = message.Content.Trim(),
                })
            .ToArray();

        var payload = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["input"] = messages,
            ["reasoning"] = new
            {
                effort = string.IsNullOrWhiteSpace(request.ReasoningEffort)
                    ? "high"
                    : request.ReasoningEffort,
            },
            ["text"] = new
            {
                verbosity = string.IsNullOrWhiteSpace(request.Verbosity)
                    ? "medium"
                    : request.Verbosity,
            },
        };

        if (request.EnableWebSearch)
        {
            payload["tools"] = new object[]
            {
                new { type = "web_search" },
            };
        }

        return JsonSerializer.Serialize(payload);
    }

    private static string? ExtractApiError(string responseBody)
    {
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (document.RootElement.TryGetProperty("error", out var error)
                && error.TryGetProperty("message", out var messageElement)
                && messageElement.ValueKind == JsonValueKind.String)
            {
                return messageElement.GetString();
            }
        }
        catch
        {
        }

        return null;
    }

    private static string? ExtractModel(string responseBody)
    {
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (document.RootElement.TryGetProperty("model", out var modelElement)
                && modelElement.ValueKind == JsonValueKind.String)
            {
                return modelElement.GetString();
            }
        }
        catch
        {
        }

        return null;
    }

    private static string ExtractOutputText(string responseBody)
    {
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (document.RootElement.TryGetProperty("output_text", out var outputTextElement)
                && outputTextElement.ValueKind == JsonValueKind.String)
            {
                return outputTextElement.GetString() ?? string.Empty;
            }

            if (!document.RootElement.TryGetProperty("output", out var outputElement)
                || outputElement.ValueKind != JsonValueKind.Array)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            foreach (var item in outputElement.EnumerateArray())
            {
                if (!item.TryGetProperty("content", out var contentElement)
                    || contentElement.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var content in contentElement.EnumerateArray())
                {
                    if (!content.TryGetProperty("text", out var textElement)
                        || textElement.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    if (builder.Length > 0)
                    {
                        builder.AppendLine();
                        builder.AppendLine();
                    }

                    builder.Append(textElement.GetString());
                }
            }

            return builder.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }
}
