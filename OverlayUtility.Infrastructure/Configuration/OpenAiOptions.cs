namespace OverlayUtility.Infrastructure.Configuration;

/// <summary>
/// Configuration for the OpenAI assistant integration. Bound from the
/// <c>OverlayUtility:OpenAI</c> section of <c>appsettings.json</c>.
///
/// The API key is intentionally NOT in this class — it comes from the
/// <c>OPENAI_API_KEY</c> environment variable and is read at use-time
/// by the service, never persisted to configuration files or logged.
/// </summary>
public sealed class OpenAiOptions
{
    public const string SectionName = "OverlayUtility:OpenAI";

    /// <summary>
    /// Model to use for chat completions. Environment variable
    /// <c>OVERLAYUTILITY_OPENAI_MODEL</c> overrides this at runtime.
    /// </summary>
    public string Model { get; set; } = "gpt-5.4";

    /// <summary>
    /// Base URL for the OpenAI-compatible API. Environment variable
    /// <c>OVERLAYUTILITY_OPENAI_BASE_URL</c> overrides this at runtime.
    /// </summary>
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";
}
