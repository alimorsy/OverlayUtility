namespace OverlayUtility.Core.Interfaces;

public interface INotificationService
{
    Task NotifyAsync(string title, string message, CancellationToken cancellationToken);
}
