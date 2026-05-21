using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Services;

public sealed class OverlayWindowStateStore : IOverlayWindowStateStore
{
    public OverlayWindowState CurrentState { get; private set; } = OverlayWindowState.Default();

    public event EventHandler<OverlayWindowState>? StateChanged;

    public void SetState(OverlayWindowState state)
    {
        Publish(state);
    }

    public void AnchorTo(OverlayAnchoredPlacement placement, OverlayPoint currentPosition)
    {
        var nextState = CurrentState with
        {
            IsAnchored = true,
            RightMargin = placement.RightMargin,
            TopMargin = placement.TopMargin,
            FloatingPosition = currentPosition,
        };

        Publish(nextState);
    }

    public void UnanchorAt(OverlayPoint currentPosition)
    {
        Publish(
            CurrentState with
            {
                IsAnchored = false,
                FloatingPosition = currentPosition,
            });
    }

    public void UpdateFloatingPosition(OverlayPoint position)
    {
        if (CurrentState.IsAnchored)
        {
            return;
        }

        Publish(CurrentState with { FloatingPosition = position });
    }

    private void Publish(OverlayWindowState nextState)
    {
        if (nextState == CurrentState)
        {
            return;
        }

        CurrentState = nextState;
        StateChanged?.Invoke(this, nextState);
    }
}
