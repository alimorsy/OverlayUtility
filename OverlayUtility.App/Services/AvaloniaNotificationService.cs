using Avalonia.Threading;
using OverlayUtility.App.Styling;
using OverlayUtility.Core.Interfaces;

namespace OverlayUtility.App.Services;

public sealed class AvaloniaNotificationService : INotificationService
{
    private readonly IOverlayThemeService _overlayThemeService;

    public AvaloniaNotificationService(IOverlayThemeService overlayThemeService)
    {
        _overlayThemeService = overlayThemeService;
    }

    public Task NotifyAsync(string title, string message, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Dispatcher.UIThread.InvokeAsync(
            () =>
            {
                var window = new NotificationWindow(title, message);
                _overlayThemeService.ApplyWindowTheme(window, OverlayThemedWindowKind.Notification);
                window.Show();
            }).GetTask();
    }
}
