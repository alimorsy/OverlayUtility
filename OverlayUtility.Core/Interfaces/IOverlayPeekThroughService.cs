using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

/// <summary>
/// Applies and clears a see-through region on the overlay window.
/// </summary>
/// <remarks>
/// The contract deliberately avoids any native-handle types so Core stays platform-neutral.
/// Platform implementations pattern-match <see cref="OverlayPeekTarget.NativeHandle"/> to the
/// concrete type they understand (e.g. <c>IntPtr</c> on Windows) and fall back to an
/// unsupported no-op otherwise.
/// </remarks>
public interface IOverlayPeekThroughService : IDisposable
{
    bool IsSupported { get; }

    /// <summary>
    /// Applies or updates the peek-through region for the supplied target.
    /// </summary>
    void Update(OverlayPeekTarget target);

    /// <summary>
    /// Clears any currently applied peek-through region. Safe to call when nothing is applied.
    /// </summary>
    void Reset();
}
