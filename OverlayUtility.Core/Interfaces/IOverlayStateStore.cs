using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

/// <summary>
/// Publishes and observes the overlay widget snapshot that the UI renders.
/// </summary>
/// <remarks>
/// Implementations make no guarantees about the thread on which <see cref="SnapshotChanged"/>
/// is raised. Subscribers that need to mutate UI state must marshal onto their own synchronization
/// context (for example, <c>Dispatcher.UIThread</c> in Avalonia) before touching observable state.
/// <para>
/// <see cref="CurrentSnapshot"/> reads and <see cref="Publish"/> writes may also interleave across
/// threads; callers should treat every read as a point-in-time value and not assume it matches
/// the most recent <see cref="SnapshotChanged"/> invocation.
/// </para>
/// </remarks>
public interface IOverlayStateStore
{
    /// <summary>
    /// Gets the most recently published snapshot. May be observed from any thread.
    /// </summary>
    OverlayStateSnapshot CurrentSnapshot { get; }

    /// <summary>
    /// Raised whenever a new snapshot is published. May fire on any thread — subscribers are
    /// responsible for marshaling to the context they need.
    /// </summary>
    event EventHandler<OverlayStateSnapshot>? SnapshotChanged;

    /// <summary>
    /// Replaces the current snapshot and notifies subscribers. Safe to call from any thread.
    /// </summary>
    void Publish(OverlayStateSnapshot snapshot);
}
