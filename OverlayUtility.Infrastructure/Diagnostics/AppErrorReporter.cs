using Microsoft.Extensions.Logging;
using OverlayUtility.Core.Diagnostics;
using System.Collections.Concurrent;

namespace OverlayUtility.Infrastructure.Diagnostics;

/// <summary>
/// Default <see cref="IAppErrorReporter"/> implementation. Every call fans out to three places:
/// the <c>ILogger</c> pipeline (which Serilog persists to disk), an in-memory ring buffer capped
/// at <see cref="MaxRetainedErrors"/> entries for the Settings UI to render, and a synchronous
/// <see cref="IAppErrorReporter.ErrorReported"/> event that view models subscribe to. The report
/// path is guarded: any exception raised inside the logger or the event dispatch is swallowed so
/// a bug in a subscriber can never take down a catch block that was trying to recover from an
/// unrelated failure.
/// </summary>
public sealed class AppErrorReporter : IAppErrorReporter
{
    public const int MaxRetainedErrors = 200;

    private readonly ILogger<AppErrorReporter> _logger;
    private readonly ConcurrentQueue<AppError> _errors = new();
    private long _nextId;

    public AppErrorReporter(ILogger<AppErrorReporter> logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<AppError> Recent => _errors.Reverse().ToArray();

    public event EventHandler<AppErrorEventArgs>? ErrorReported;

    public void Report(
        string source,
        string operation,
        Exception? exception,
        ErrorSeverity severity = ErrorSeverity.Error,
        string? message = null)
    {
        var resolvedMessage = message
            ?? exception?.Message
            ?? $"{operation} failed.";

        var error = new AppError(
            Id: Interlocked.Increment(ref _nextId),
            OccurredAtUtc: DateTimeOffset.UtcNow,
            Severity: severity,
            Source: source,
            Operation: operation,
            Message: resolvedMessage,
            ExceptionType: exception?.GetType().FullName,
            ExceptionDetail: exception?.ToString(),
            TraceId: AppError.CaptureCurrentTraceId());

        try
        {
            LogError(error, exception);
        }
        catch
        {
            // Never let a logger failure crash the catch block we were called from.
        }

        _errors.Enqueue(error);
        while (_errors.Count > MaxRetainedErrors && _errors.TryDequeue(out _))
        {
        }

        try
        {
            ErrorReported?.Invoke(this, new AppErrorEventArgs(error));
        }
        catch
        {
            // Subscribers are not allowed to break reporting.
        }
    }

    public void Clear()
    {
        while (_errors.TryDequeue(out _))
        {
        }
    }

    private void LogError(AppError error, Exception? exception)
    {
        const string template = "[{ErrorSource}] {ErrorOperation}: {ErrorMessage} (TraceId={TraceId})";
        switch (error.Severity)
        {
            case ErrorSeverity.Information:
                _logger.LogInformation(exception, template, error.Source, error.Operation, error.Message, error.TraceId);
                break;
            case ErrorSeverity.Warning:
                _logger.LogWarning(exception, template, error.Source, error.Operation, error.Message, error.TraceId);
                break;
            case ErrorSeverity.Critical:
                _logger.LogCritical(exception, template, error.Source, error.Operation, error.Message, error.TraceId);
                break;
            default:
                _logger.LogError(exception, template, error.Source, error.Operation, error.Message, error.TraceId);
                break;
        }
    }
}
