using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Widgets;

namespace OverlayUtility.Infrastructure.Services;

/// <summary>
/// Builds <see cref="OverlayStateSnapshot"/> instances from widget configurations by routing
/// each configuration to the <see cref="IWidgetProvider"/> that handles its kind. Stateless —
/// providers hold the cached data that <see cref="IWidgetProvider.Build"/> renders from.
/// </summary>
public sealed class WidgetSnapshotComposer
{
    private readonly IReadOnlyDictionary<OverlayWidgetKind, IWidgetProvider> _providersByKind;

    public WidgetSnapshotComposer(IEnumerable<IWidgetProvider> widgetProviders)
    {
        var lookup = new Dictionary<OverlayWidgetKind, IWidgetProvider>();
        foreach (var provider in widgetProviders)
        {
            foreach (var kind in provider.HandledKinds)
            {
                lookup[kind] = provider;
            }
        }
        _providersByKind = lookup;
    }

    public OverlayStateSnapshot BuildSnapshot(
        IReadOnlyList<WidgetConfiguration> configurations,
        OverlayWidgetDisplayMode displayMode)
    {
        var widgets = configurations
            .Where(configuration => configuration.Enabled)
            .OrderBy(configuration => configuration.SortOrder)
            .Select(BuildWidget)
            .ToArray();

        return new OverlayStateSnapshot(displayMode, widgets);
    }

    private OverlayWidget BuildWidget(WidgetConfiguration configuration)
    {
        if (_providersByKind.TryGetValue(configuration.Kind, out var provider))
        {
            return provider.Build(configuration);
        }

        var title = configuration.DisplayName;
        return new OverlayWidget(
            Id: configuration.Id,
            Kind: configuration.Kind,
            Order: configuration.SortOrder,
            Title: title,
            State: WidgetFetchState.Unsupported,
            LastUpdatedUtc: null,
            StandardLayout: WidgetLayoutBuilder.BuildStandardLayout("UNSUPPORTED", title, "No provider for this widget kind"),
            CompactLayout: WidgetLayoutBuilder.BuildCompactLayout(WidgetLayoutBuilder.Shorten(title, 6), "N/A"));
    }
}
