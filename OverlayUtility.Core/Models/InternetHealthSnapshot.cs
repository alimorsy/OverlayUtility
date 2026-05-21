namespace OverlayUtility.Core.Models;

public sealed record InternetHealthSnapshot(
    string ProbeKey,
    string Target,
    DateTimeOffset CapturedAtUtc,
    bool IsOnline,
    double? CurrentLatencyMilliseconds,
    double? AverageLatencyMilliseconds,
    DateTimeOffset? LastSuccessfulProbeUtc,
    int ConsecutiveFailureCount,
    int TotalProbeCount,
    int TotalDroppedProbeCount,
    WidgetFetchState State,
    string? ErrorMessage);
