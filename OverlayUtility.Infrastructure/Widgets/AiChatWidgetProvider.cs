using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Widgets;

/// <summary>
/// AI assistant chat widget. Builds directly from the assistant service's status snapshot;
/// no cached state, no poll schedule.
/// </summary>
public sealed class AiChatWidgetProvider : IWidgetProvider
{
    private static readonly IReadOnlySet<OverlayWidgetKind> _handledKinds =
        new HashSet<OverlayWidgetKind> { OverlayWidgetKind.AiChat };

    private readonly IAiAssistantService _aiAssistantService;

    public AiChatWidgetProvider(IAiAssistantService aiAssistantService)
    {
        _aiAssistantService = aiAssistantService;
    }

    public IReadOnlySet<OverlayWidgetKind> HandledKinds => _handledKinds;

    public Task RefreshAsync(
        IReadOnlyList<WidgetConfiguration> enabledConfigurations,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    public OverlayWidget Build(WidgetConfiguration configuration)
    {
        var status = _aiAssistantService.GetStatus();

        return new OverlayWidget(
            Id: configuration.Id,
            Kind: configuration.Kind,
            Order: configuration.SortOrder,
            Title: configuration.DisplayName,
            State: status.IsConfigured ? WidgetFetchState.Success : WidgetFetchState.Stale,
            LastUpdatedUtc: null,
            StandardLayout: WidgetLayoutBuilder.BuildStandardLayout(
                eyebrow: "AI CHAT",
                value: status.PrimaryText,
                meta: status.SecondaryText),
            CompactLayout: WidgetLayoutBuilder.BuildCompactLayout(
                label: "AI",
                value: status.IsConfigured ? "Ready" : "Setup"),
            Interaction: new OverlayWidgetInteraction(OverlayWidgetInteractionKind.AiChat));
    }

    public void OnWidgetRemoved(string widgetId)
    {
    }

    public void InvalidateRefreshSchedule()
    {
    }
}
