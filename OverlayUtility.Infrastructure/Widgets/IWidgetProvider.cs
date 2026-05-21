using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Widgets;

/// <summary>
/// A per-family widget provider. Each provider is responsible for one or more related
/// <see cref="OverlayWidgetKind"/> values — it both refreshes the data those kinds need and
/// builds the <see cref="OverlayWidget"/> projection the overlay renders.
///
/// Splitting the previous monolithic coordinator into providers keeps each widget family
/// self-contained: adding a new kind means creating a single provider class instead of
/// touching refresh, build and cleanup code in three separate locations.
/// </summary>
public interface IWidgetProvider
{
    /// <summary>
    /// The widget kinds this provider handles. The coordinator uses this set to route
    /// configurations to the correct provider during refresh and build.
    /// </summary>
    IReadOnlySet<OverlayWidgetKind> HandledKinds { get; }

    /// <summary>
    /// Refreshes any data backing the widgets this provider handles. Called on every
    /// coordinator tick; the provider is responsible for honouring per-widget poll intervals
    /// internally to avoid over-polling expensive sources.
    /// </summary>
    Task RefreshAsync(
        IReadOnlyList<WidgetConfiguration> enabledConfigurations,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>
    /// Builds a rendered <see cref="OverlayWidget"/> for the supplied configuration using
    /// the provider's current cached data.
    /// </summary>
    OverlayWidget Build(WidgetConfiguration configuration);

    /// <summary>
    /// Notifies the provider that a widget was removed so it can drop any per-widget cache
    /// entries (snapshots, poll schedules, external probe state).
    /// </summary>
    void OnWidgetRemoved(string widgetId);

    /// <summary>
    /// Drops any internal next-refresh-due timestamps so the next tick refreshes unconditionally.
    /// Called by the coordinator after user mutations.
    /// </summary>
    void InvalidateRefreshSchedule();
}
