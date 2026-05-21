namespace OverlayUtility.Core.Models;

public sealed record AiAssistantRequest(
    IReadOnlyList<AiChatMessage> Messages,
    bool EnableWebSearch,
    string? Model = null,
    string? ReasoningEffort = null,
    string? Verbosity = null);
