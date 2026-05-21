namespace OverlayUtility.Core.Models;

public sealed record AiAssistantStatusSnapshot(
    bool IsConfigured,
    string Model,
    string PrimaryText,
    string SecondaryText);
