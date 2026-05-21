using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Services;

namespace OverlayUtility.Infrastructure.Tests;

public class OverlayWindowStateStoreTests
{
    [Fact]
    public void Unpinning_Uses_Current_Window_Position_When_No_Floating_Position_Exists()
    {
        var store = new OverlayWindowStateStore();
        var currentPosition = new OverlayPoint(1400, 96);

        store.UnanchorAt(currentPosition);

        Assert.False(store.CurrentState.IsAnchored);
        Assert.Equal(currentPosition, store.CurrentState.FloatingPosition);
    }

    [Fact]
    public void Pinning_Captures_Current_Position_As_Anchored_Settings()
    {
        var store = new OverlayWindowStateStore();
        var currentPosition = new OverlayPoint(820, 420);
        var placement = new OverlayAnchoredPlacement(
            RightMargin: 640,
            TopMargin: 420);

        store.UnanchorAt(currentPosition);
        store.AnchorTo(placement, currentPosition);

        Assert.True(store.CurrentState.IsAnchored);
        Assert.Equal(placement.RightMargin, store.CurrentState.RightMargin);
        Assert.Equal(placement.TopMargin, store.CurrentState.TopMargin);
        Assert.Equal(currentPosition, store.CurrentState.FloatingPosition);
    }

    [Fact]
    public void Unpinning_Uses_Current_Anchored_Position_Instead_Of_An_Old_Floating_Position()
    {
        var store = new OverlayWindowStateStore();
        var oldFloatingPosition = new OverlayPoint(820, 420);
        var currentAnchoredPosition = new OverlayPoint(1500, 84);

        store.UnanchorAt(oldFloatingPosition);
        store.AnchorTo(
            new OverlayAnchoredPlacement(
                RightMargin: 140,
                TopMargin: 84),
            oldFloatingPosition);
        store.UnanchorAt(currentAnchoredPosition);

        Assert.False(store.CurrentState.IsAnchored);
        Assert.Equal(currentAnchoredPosition, store.CurrentState.FloatingPosition);
    }
}
