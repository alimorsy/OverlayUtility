namespace OverlayUtility.Core.Models;

public sealed record HotkeyBinding(
    string Id,
    HotkeyCommandKind CommandKind,
    string Gesture,
    string? ActionId,
    bool Enabled);
