namespace OverlayUtility.Core.Models;

/// <summary>
/// Describes the overlay window surface a peek-through implementation should operate on.
/// </summary>
/// <remarks>
/// <see cref="NativeHandle"/> is intentionally typed as <see cref="object"/> so that Core can
/// declare the contract without referencing platform-specific types. Platform implementations
/// pattern-match the handle to the concrete native type they understand.
/// </remarks>
public sealed record OverlayPeekTarget(
    object NativeHandle,
    OverlayWindowFrame Frame,
    bool IsVisible);
