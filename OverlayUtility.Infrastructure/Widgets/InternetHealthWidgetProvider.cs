using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Widgets;

/// <summary>
/// Internet health widgets. Maintains a per-widget <see cref="InternetHealthSnapshot"/>
/// cache and schedule so multiple overlays can watch different targets at different
/// cadences. Cleans up probes when widgets are removed.
/// </summary>
public sealed class InternetHealthWidgetProvider : IWidgetProvider
{
    private static readonly IReadOnlySet<OverlayWidgetKind> _handledKinds =
        new HashSet<OverlayWidgetKind> { OverlayWidgetKind.InternetHealth };

    private readonly IInternetProbeService _internetProbeService;
    private readonly Dictionary<string, InternetHealthSnapshot> _lastSnapshots = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _nextRefreshUtcByWidgetId = new(StringComparer.Ordinal);

    public InternetHealthWidgetProvider(IInternetProbeService internetProbeService)
    {
        _internetProbeService = internetProbeService;
    }

    public IReadOnlySet<OverlayWidgetKind> HandledKinds => _handledKinds;

    public async Task RefreshAsync(
        IReadOnlyList<WidgetConfiguration> enabledConfigurations,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var internetConfigurations = enabledConfigurations
            .Where(configuration => configuration.Kind == OverlayWidgetKind.InternetHealth)
            .ToArray();

        if (internetConfigurations.Length == 0)
        {
            foreach (var probeKey in _lastSnapshots.Keys.ToArray())
            {
                _internetProbeService.RemoveProbe(probeKey);
            }

            _lastSnapshots.Clear();
            _nextRefreshUtcByWidgetId.Clear();
            return;
        }

        var activeWidgetIds = internetConfigurations
            .Select(configuration => configuration.Id)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var staleWidgetId in _lastSnapshots.Keys.Except(activeWidgetIds).ToArray())
        {
            _lastSnapshots.Remove(staleWidgetId);
            _nextRefreshUtcByWidgetId.Remove(staleWidgetId);
            _internetProbeService.RemoveProbe(staleWidgetId);
        }

        foreach (var configuration in internetConfigurations)
        {
            if (_lastSnapshots.ContainsKey(configuration.Id)
                && _nextRefreshUtcByWidgetId.TryGetValue(configuration.Id, out var nextRefreshUtc)
                && now < nextRefreshUtc)
            {
                continue;
            }

            var target = configuration.Payload is InternetWidgetPayload internetPayload
                && !string.IsNullOrWhiteSpace(internetPayload.Target)
                ? internetPayload.Target
                : null;

            _lastSnapshots[configuration.Id] = await _internetProbeService.ProbeAsync(
                configuration.Id,
                target,
                cancellationToken);
            _nextRefreshUtcByWidgetId[configuration.Id] =
                now.AddSeconds(Math.Max(1, configuration.PollIntervalSeconds));
        }
    }

    public OverlayWidget Build(WidgetConfiguration configuration)
    {
        _lastSnapshots.TryGetValue(configuration.Id, out var snapshot);
        var primaryText = snapshot is null
            ? "--"
            : snapshot.IsOnline && snapshot.CurrentLatencyMilliseconds is not null
                ? $"{snapshot.CurrentLatencyMilliseconds:0} ms"
                : "Offline";
        var secondaryText = snapshot is null
            ? "Checking..."
            : snapshot.IsOnline
                ? $"Avg {snapshot.AverageLatencyMilliseconds:0} ms"
                : snapshot.ErrorMessage ?? "Unavailable";

        return new OverlayWidget(
            Id: configuration.Id,
            Kind: configuration.Kind,
            Order: configuration.SortOrder,
            Title: configuration.DisplayName,
            State: snapshot?.State ?? WidgetFetchState.Loading,
            LastUpdatedUtc: snapshot?.CapturedAtUtc,
            StandardLayout: BuildStandardLayout(configuration, primaryText, secondaryText, snapshot),
            CompactLayout: BuildCompactLayout(primaryText, snapshot),
            Interaction: new OverlayWidgetInteraction(OverlayWidgetInteractionKind.InternetDashboard, configuration.Id));
    }

    public void OnWidgetRemoved(string widgetId)
    {
        _lastSnapshots.Remove(widgetId);
        _nextRefreshUtcByWidgetId.Remove(widgetId);
        _internetProbeService.RemoveProbe(widgetId);
    }

    public void InvalidateRefreshSchedule()
    {
        _nextRefreshUtcByWidgetId.Clear();
    }

    private static OverlayWidgetLayout BuildStandardLayout(
        WidgetConfiguration configuration,
        string primaryText,
        string secondaryText,
        InternetHealthSnapshot? snapshot)
    {
        var eyebrow = string.IsNullOrWhiteSpace(configuration.DisplayName)
            ? "INTERNET"
            : configuration.DisplayName.ToUpperInvariant();

        return WidgetLayoutBuilder.BuildStandardLayout(
            eyebrow: eyebrow,
            value: primaryText,
            meta: secondaryText,
            indicator: BuildIndicator(snapshot));
    }

    private static OverlayWidgetLayout BuildCompactLayout(string primaryText, InternetHealthSnapshot? snapshot)
    {
        return WidgetLayoutBuilder.BuildCompactLayout(
            label: "NET",
            value: WidgetLayoutBuilder.CompactNetworkText(primaryText),
            indicator: BuildIndicator(snapshot));
    }

    private static OverlayWidgetIndicator? BuildIndicator(InternetHealthSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return new OverlayWidgetIndicator(
                OverlayWidgetIndicatorVisual.Dot,
                OverlayWidgetIndicatorTone.Neutral,
                "Waiting for probe result");
        }

        if (snapshot.ConsecutiveFailureCount > 5)
        {
            return new OverlayWidgetIndicator(
                OverlayWidgetIndicatorVisual.Disconnected,
                OverlayWidgetIndicatorTone.Danger,
                $"Disconnected after {snapshot.ConsecutiveFailureCount} consecutive dropped probes");
        }

        if (snapshot.ConsecutiveFailureCount > 2)
        {
            return new OverlayWidgetIndicator(
                OverlayWidgetIndicatorVisual.Warning,
                OverlayWidgetIndicatorTone.Warning,
                $"Warning: {snapshot.ConsecutiveFailureCount} consecutive dropped probes");
        }

        if (!snapshot.IsOnline || snapshot.CurrentLatencyMilliseconds is null)
        {
            return new OverlayWidgetIndicator(
                OverlayWidgetIndicatorVisual.Dot,
                OverlayWidgetIndicatorTone.Neutral,
                "Internet probe is unavailable");
        }

        if (snapshot.CurrentLatencyMilliseconds < 90)
        {
            return new OverlayWidgetIndicator(
                OverlayWidgetIndicatorVisual.Dot,
                OverlayWidgetIndicatorTone.Success,
                $"Healthy latency: {snapshot.CurrentLatencyMilliseconds:0} ms");
        }

        if (snapshot.CurrentLatencyMilliseconds <= 400)
        {
            return new OverlayWidgetIndicator(
                OverlayWidgetIndicatorVisual.Dot,
                OverlayWidgetIndicatorTone.Warning,
                $"Elevated latency: {snapshot.CurrentLatencyMilliseconds:0} ms");
        }

        return new OverlayWidgetIndicator(
            OverlayWidgetIndicatorVisual.Dot,
            OverlayWidgetIndicatorTone.Danger,
            $"High latency: {snapshot.CurrentLatencyMilliseconds:0} ms");
    }
}
