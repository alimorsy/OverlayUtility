using OverlayUtility.Core.Diagnostics;

namespace OverlayUtility.Infrastructure.Tests.Fakes;

/// <summary>
/// No-op <see cref="IAppErrorReporter"/> for tests that exercise code paths with catch blocks
/// but do not care about the reporting behavior. Tests that DO care assert against
/// <see cref="RecordingAppErrorReporter"/> instead.
/// </summary>
internal sealed class NullAppErrorReporter : IAppErrorReporter
{
    public static readonly NullAppErrorReporter Instance = new();

    public IReadOnlyList<AppError> Recent => Array.Empty<AppError>();

    public event EventHandler<AppErrorEventArgs>? ErrorReported
    {
        add { }
        remove { }
    }

    public void Report(string source, string operation, Exception? exception, ErrorSeverity severity = ErrorSeverity.Error, string? message = null)
    {
    }

    public void Clear()
    {
    }
}

/// <summary>
/// Recording double that tests can assert against when they want to verify a specific failure
/// was funneled through the reporter.
/// </summary>
internal sealed class RecordingAppErrorReporter : IAppErrorReporter
{
    private readonly List<AppError> _errors = new();
    private long _nextId;

    public IReadOnlyList<AppError> Recent
    {
        get
        {
            lock (_errors)
            {
                return _errors.AsEnumerable().Reverse().ToArray();
            }
        }
    }

    public event EventHandler<AppErrorEventArgs>? ErrorReported;

    public void Report(string source, string operation, Exception? exception, ErrorSeverity severity = ErrorSeverity.Error, string? message = null)
    {
        var error = new AppError(
            Id: Interlocked.Increment(ref _nextId),
            OccurredAtUtc: DateTimeOffset.UtcNow,
            Severity: severity,
            Source: source,
            Operation: operation,
            Message: message ?? exception?.Message ?? $"{operation} failed.",
            ExceptionType: exception?.GetType().FullName,
            ExceptionDetail: exception?.ToString(),
            TraceId: null);

        lock (_errors)
        {
            _errors.Add(error);
        }

        ErrorReported?.Invoke(this, new AppErrorEventArgs(error));
    }

    public void Clear()
    {
        lock (_errors)
        {
            _errors.Clear();
        }
    }
}
