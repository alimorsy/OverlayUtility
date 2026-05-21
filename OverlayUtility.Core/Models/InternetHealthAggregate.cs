namespace OverlayUtility.Core.Models;

public sealed record InternetHealthAggregate(
    int ProbeCount,
    int SuccessfulProbeCount,
    int DroppedProbeCount,
    double? AverageLatencyMilliseconds)
{
    public double DropPercentage => ProbeCount == 0
        ? 0
        : (double)DroppedProbeCount / ProbeCount * 100d;
}
