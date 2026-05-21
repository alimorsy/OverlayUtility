namespace OverlayUtility.Core.Interfaces;

public interface IReminderScheduler
{
    Task CheckAsync(CancellationToken cancellationToken);
}
