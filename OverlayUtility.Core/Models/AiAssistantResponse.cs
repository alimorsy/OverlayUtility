namespace OverlayUtility.Core.Models;

public sealed record AiAssistantResponse(
    bool Success,
    string Content,
    string Model,
    DateTimeOffset ReceivedAtUtc,
    string? ErrorMessage = null);
