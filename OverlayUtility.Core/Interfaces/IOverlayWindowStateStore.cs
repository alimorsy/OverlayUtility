using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface IOverlayWindowStateStore
{
    OverlayWindowState CurrentState { get; }

    event EventHandler<OverlayWindowState>? StateChanged;

    void SetState(OverlayWindowState state);

    void AnchorTo(OverlayAnchoredPlacement placement, OverlayPoint currentPosition);

    void UnanchorAt(OverlayPoint currentPosition);

    void UpdateFloatingPosition(OverlayPoint position);
}
