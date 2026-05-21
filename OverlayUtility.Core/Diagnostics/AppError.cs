using System.Diagnostics;

namespace OverlayUtility.Core.Diagnostics;

/// <summary>
/// A single captured error. The <see cref="Exception"/> string is pre-rendered during capture
/// so the view models can bind to it without needing reflection, and so the record survives
/// being stored in a long-lived queue after the original exception object is gone.
/// </summary>
public sealed record AppError(
    long Id,
    DateTimeOffset OccurredAtUtc,
    ErrorSeverity Severity,
    string Source,
    string Operation,
    string Message,
    string? ExceptionType,
    string? ExceptionDetail,
    string? TraceId)
{
    /// <summary>
    /// Captures the current <see cref="Activity.Current"/> trace ID (if any) at error-report
    /// time. This ties error reports to the distributed trace that was active when the error
    /// occurred, making it possible to correlate errors across services or across log queries.
    /// </summary>
    public static string? CaptureCurrentTraceId()
    {
        return Activity.Current?.TraceId.ToString();
    }
}
