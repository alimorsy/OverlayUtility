using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface ISystemMetricsProvider
{
    Task<SystemMetricsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken);
}
