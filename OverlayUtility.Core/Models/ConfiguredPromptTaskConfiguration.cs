namespace OverlayUtility.Core.Models;

public sealed record ConfiguredPromptTaskConfiguration(
    string NotificationTitle,
    string SystemPrompt,
    string UserPrompt,
    bool EnableWebSearch,
    string? Model,
    string? ReasoningEffort,
    string? Verbosity,
    string? OutputFileName);
