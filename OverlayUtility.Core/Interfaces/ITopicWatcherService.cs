namespace OverlayUtility.Core.Interfaces;

public interface ITopicWatcherService
{
    Task CheckAsync(CancellationToken cancellationToken);
}
