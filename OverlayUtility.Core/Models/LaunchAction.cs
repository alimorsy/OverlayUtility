namespace OverlayUtility.Core.Models;

public sealed record LaunchAction(
    string Id,
    string Label,
    LaunchActionType ActionType,
    string Target,
    string? Arguments,
    bool Enabled,
    string? IconPath);
