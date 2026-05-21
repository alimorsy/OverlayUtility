using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface IOverlayCommandDispatcher
{
    Task AddClockWidgetAsync(CancellationToken cancellationToken);

    Task UpsertWidgetAsync(WidgetConfiguration configuration, CancellationToken cancellationToken);

    Task MoveWidgetAsync(string widgetId, int targetIndex, CancellationToken cancellationToken);

    Task RemoveWidgetAsync(string widgetId, CancellationToken cancellationToken);

    Task ToggleCompactModeAsync(CancellationToken cancellationToken);

    Task RefreshNowAsync(CancellationToken cancellationToken);
}
