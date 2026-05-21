namespace OverlayUtility.Core.Interfaces;

public interface IScheduledTaskScheduler
{
    Task CheckAsync(CancellationToken cancellationToken);
}
