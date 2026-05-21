using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface IInternetProbeService
{
    Task<InternetHealthSnapshot> ProbeAsync(string probeKey, string? target, CancellationToken cancellationToken);

    InternetHealthStatisticsSnapshot GetStatisticsSnapshot(string probeKey, string? target = null);

    void RemoveProbe(string probeKey);
}
