namespace OverlayUtility.Core.Models;

public sealed record SystemMetricsSnapshot(
    DateTimeOffset CapturedAtUtc,
    double CpuUsagePercent,
    double MemoryUsagePercent);
