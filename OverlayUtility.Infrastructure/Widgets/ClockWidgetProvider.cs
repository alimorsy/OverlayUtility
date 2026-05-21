using System.Globalization;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Widgets;

/// <summary>
/// Clock widget. Reads the current local time from <see cref="IClockSource"/> on every
/// refresh — there is no per-widget poll interval because the cost of a single
/// <see cref="DateTimeOffset.Now"/> call is trivial.
/// </summary>
public sealed class ClockWidgetProvider : IWidgetProvider
{
    private static readonly IReadOnlySet<OverlayWidgetKind> _handledKinds =
        new HashSet<OverlayWidgetKind> { OverlayWidgetKind.Clock };

    private readonly IClockSource _clockSource;
    private ClockSnapshot _lastSnapshot;

    public ClockWidgetProvider(IClockSource clockSource)
    {
        _clockSource = clockSource;
        // Seed from the injected source so the first Build() call has a real value without
        // ever touching DateTimeOffset.Now directly.
        _lastSnapshot = _clockSource.GetSnapshot();
    }

    public IReadOnlySet<OverlayWidgetKind> HandledKinds => _handledKinds;

    public Task RefreshAsync(
        IReadOnlyList<WidgetConfiguration> enabledConfigurations,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        _lastSnapshot = _clockSource.GetSnapshot();
        return Task.CompletedTask;
    }

    public OverlayWidget Build(WidgetConfiguration configuration)
    {
        var localTime = _lastSnapshot.Timestamp.ToLocalTime();
        var valueText = localTime.ToString("HH:mm:ss", CultureInfo.CurrentCulture);
        var eyebrowText = localTime.ToString("ddd, MMM d", CultureInfo.CurrentCulture).ToUpperInvariant();

        return new OverlayWidget(
            Id: configuration.Id,
            Kind: configuration.Kind,
            Order: configuration.SortOrder,
            Title: configuration.DisplayName,
            State: WidgetFetchState.Success,
            LastUpdatedUtc: _lastSnapshot.Timestamp,
            StandardLayout: WidgetLayoutBuilder.BuildStandardLayout(eyebrowText, valueText),
            CompactLayout: WidgetLayoutBuilder.BuildCompactLayout("TIME", WidgetLayoutBuilder.CompactClockText(valueText)));
    }

    public void OnWidgetRemoved(string widgetId)
    {
    }

    public void InvalidateRefreshSchedule()
    {
    }
}
