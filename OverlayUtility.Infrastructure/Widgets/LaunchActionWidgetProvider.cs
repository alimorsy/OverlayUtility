using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Widgets;

/// <summary>
/// Launch-action widgets. Caches an id→<see cref="LaunchAction"/> dictionary so multiple
/// action widgets share one full-table load, and refreshes the cache on a coarse interval.
/// </summary>
public sealed class LaunchActionWidgetProvider : IWidgetProvider
{
    private static readonly IReadOnlySet<OverlayWidgetKind> _handledKinds =
        new HashSet<OverlayWidgetKind> { OverlayWidgetKind.LaunchAction };

    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(15);

    private readonly ISettingsStore _settingsStore;
    private Dictionary<string, LaunchAction> _launchActions = new(StringComparer.Ordinal);
    private DateTimeOffset _nextRefreshUtc = DateTimeOffset.MinValue;

    public LaunchActionWidgetProvider(ISettingsStore settingsStore)
    {
        _settingsStore = settingsStore;
    }

    public IReadOnlySet<OverlayWidgetKind> HandledKinds => _handledKinds;

    public async Task RefreshAsync(
        IReadOnlyList<WidgetConfiguration> enabledConfigurations,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!enabledConfigurations.Any(configuration => configuration.Kind == OverlayWidgetKind.LaunchAction))
        {
            _launchActions.Clear();
            _nextRefreshUtc = DateTimeOffset.MinValue;
            return;
        }

        if (_launchActions.Count > 0 && now < _nextRefreshUtc)
        {
            return;
        }

        _launchActions = (await _settingsStore.GetLaunchActionsAsync(cancellationToken))
            .ToDictionary(action => action.Id, action => action);
        _nextRefreshUtc = now + RefreshInterval;
    }

    public OverlayWidget Build(WidgetConfiguration configuration)
    {
        var actionId = configuration.Payload is LaunchActionWidgetPayload launchActionPayload
            ? launchActionPayload.ActionId
            : string.Empty;

        if (!_launchActions.TryGetValue(actionId, out var action))
        {
            return new OverlayWidget(
                Id: configuration.Id,
                Kind: configuration.Kind,
                Order: configuration.SortOrder,
                Title: configuration.DisplayName,
                State: WidgetFetchState.Error,
                LastUpdatedUtc: null,
                StandardLayout: WidgetLayoutBuilder.BuildStandardLayout("ACTION", "Missing", actionId),
                CompactLayout: WidgetLayoutBuilder.BuildCompactLayout("RUN", "—"),
                CommandTarget: actionId);
        }

        return new OverlayWidget(
            Id: configuration.Id,
            Kind: configuration.Kind,
            Order: configuration.SortOrder,
            Title: configuration.DisplayName,
            State: action.Enabled ? WidgetFetchState.Success : WidgetFetchState.Stale,
            LastUpdatedUtc: null,
            StandardLayout: WidgetLayoutBuilder.BuildStandardLayout("ACTION", action.Label, action.Target),
            CompactLayout: WidgetLayoutBuilder.BuildCompactLayout("RUN", action.Label),
            CommandTarget: action.Id,
            Interaction: new OverlayWidgetInteraction(OverlayWidgetInteractionKind.LaunchAction, action.Id));
    }

    public void OnWidgetRemoved(string widgetId)
    {
    }

    public void InvalidateRefreshSchedule()
    {
        _nextRefreshUtc = DateTimeOffset.MinValue;
    }
}
