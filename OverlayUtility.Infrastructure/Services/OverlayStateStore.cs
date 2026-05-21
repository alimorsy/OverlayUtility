using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.Threading;

namespace OverlayUtility.Infrastructure.Services;

public sealed class OverlayStateStore : IOverlayStateStore
{
    private OverlayStateSnapshot _currentSnapshot = OverlayStateSnapshot.Initial();

    /// <summary>
    /// Latest snapshot. Uses <see cref="Volatile.Read{T}(ref T)"/> so a reader observes
    /// an atomic reference even when <see cref="Publish"/> fires on another thread.
    /// </summary>
    public OverlayStateSnapshot CurrentSnapshot => Volatile.Read(ref _currentSnapshot);

    public event EventHandler<OverlayStateSnapshot>? SnapshotChanged;

    public void Publish(OverlayStateSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        Volatile.Write(ref _currentSnapshot, snapshot);
        SnapshotChanged?.Invoke(this, snapshot);
    }
}
