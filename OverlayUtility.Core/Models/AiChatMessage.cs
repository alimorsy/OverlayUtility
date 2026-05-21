namespace OverlayUtility.Core.Models;

public sealed record AiChatMessage(
    AiChatRole Role,
    string Content);
