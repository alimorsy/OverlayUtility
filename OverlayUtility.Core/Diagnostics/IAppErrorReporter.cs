namespace OverlayUtility.Core.Diagnostics;

/// <summary>
/// Single chokepoint for every failure that the app catches. Implementations log the error
/// via <c>ILogger</c>, retain a bounded in-memory history, and raise <see cref="ErrorReported"/>
/// so UI components can react. Callers live inside catch blocks and must not throw.
/// </summary>
/// <remarks>
/// Thread-safe: <see cref="Report"/> may be called from any thread (background services, the
/// UI thread, thread-pool work items). <see cref="Recent"/> returns a snapshot and does not
/// require synchronization on the reader side. <see cref="ErrorReported"/> is raised on the
/// caller's thread — subscribers that need to update UI state must marshal onto their own
/// synchronization context.
/// </remarks>
public interface IAppErrorReporter
{
    /// <summary>
    /// All captured errors in recency order (newest first). Intended for the Settings diagnostics
    /// tab to render. Returns a stable snapshot; the underlying store can be mutating concurrently.
    /// </summary>
    IReadOnlyList<AppError> Recent { get; }

    /// <summary>
    /// Raised on every successful report. Subscribers run synchronously; do not perform I/O
    /// on the event callback thread.
    /// </summary>
    event EventHandler<AppErrorEventArgs>? ErrorReported;

    /// <summary>
    /// Capture a failure. <paramref name="source"/> is the logical component ("ReminderScheduler",
    /// "SettingsWindow/DeleteWidget", etc.). <paramref name="operation"/> is a short verb phrase
    /// describing what was being attempted. <paramref name="exception"/> may be null for reports
    /// that are purely informational (e.g. global handlers synthesizing a marker).
    /// </summary>
    void Report(
        string source,
        string operation,
        Exception? exception,
        ErrorSeverity severity = ErrorSeverity.Error,
        string? message = null);

    /// <summary>
    /// Drop the in-memory history. Does not clear the on-disk Serilog log.
    /// </summary>
    void Clear();
}

public sealed class AppErrorEventArgs : EventArgs
{
    public AppErrorEventArgs(AppError error)
    {
        Error = error;
    }

    public AppError Error { get; }
}
