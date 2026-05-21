using Microsoft.Extensions.Logging.Abstractions;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Infrastructure.Diagnostics;

namespace OverlayUtility.Infrastructure.Tests;

/// <summary>
/// Unit coverage for the Phase B error reporter. Verifies the invariant callers depend on:
/// reporting captures into the ring buffer, raises the event, survives subscriber exceptions,
/// enforces the retention cap, and can be cleared.
/// </summary>
public sealed class AppErrorReporterTests
{
    [Fact]
    public void Report_Captures_Into_Recent_And_Raises_Event()
    {
        var reporter = new AppErrorReporter(NullLogger<AppErrorReporter>.Instance);
        AppError? captured = null;
        reporter.ErrorReported += (_, e) => captured = e.Error;

        var exception = new InvalidOperationException("boom");
        reporter.Report("TestSource", "Do thing", exception);

        Assert.NotNull(captured);
        Assert.Equal("TestSource", captured!.Source);
        Assert.Equal("Do thing", captured.Operation);
        Assert.Equal("boom", captured.Message);
        Assert.Equal(typeof(InvalidOperationException).FullName, captured.ExceptionType);
        Assert.NotNull(captured.ExceptionDetail);

        var recent = reporter.Recent;
        Assert.Single(recent);
        Assert.Equal(captured, recent[0]);
    }

    [Fact]
    public void Report_Uses_Custom_Message_When_Provided()
    {
        var reporter = new AppErrorReporter(NullLogger<AppErrorReporter>.Instance);
        reporter.Report("TestSource", "Op", exception: null, severity: ErrorSeverity.Warning, message: "custom");

        var error = Assert.Single(reporter.Recent);
        Assert.Equal("custom", error.Message);
        Assert.Equal(ErrorSeverity.Warning, error.Severity);
        Assert.Null(error.ExceptionType);
    }

    [Fact]
    public void Report_Is_Resilient_To_Subscriber_Exceptions()
    {
        var reporter = new AppErrorReporter(NullLogger<AppErrorReporter>.Instance);
        reporter.ErrorReported += (_, _) => throw new InvalidOperationException("subscriber exploded");

        // Must not throw — the reporter has to protect catch blocks from misbehaving subscribers.
        reporter.Report("TestSource", "Op", new InvalidOperationException("inner"));

        Assert.Single(reporter.Recent);
    }

    [Fact]
    public void Report_Enforces_Retention_Cap()
    {
        var reporter = new AppErrorReporter(NullLogger<AppErrorReporter>.Instance);
        for (var i = 0; i < AppErrorReporter.MaxRetainedErrors + 50; i++)
        {
            reporter.Report("Source", $"Op {i}", new InvalidOperationException($"error {i}"));
        }

        Assert.Equal(AppErrorReporter.MaxRetainedErrors, reporter.Recent.Count);
        // Recent returns newest-first, so the first entry should be the last op we reported.
        Assert.Equal($"Op {AppErrorReporter.MaxRetainedErrors + 49}", reporter.Recent[0].Operation);
    }

    [Fact]
    public void Clear_Drops_All_Entries()
    {
        var reporter = new AppErrorReporter(NullLogger<AppErrorReporter>.Instance);
        reporter.Report("Source", "Op", new InvalidOperationException("boom"));
        Assert.Single(reporter.Recent);

        reporter.Clear();

        Assert.Empty(reporter.Recent);
    }

    [Fact]
    public void Report_Assigns_Monotonic_Ids()
    {
        var reporter = new AppErrorReporter(NullLogger<AppErrorReporter>.Instance);
        reporter.Report("Source", "Op 1", new InvalidOperationException("1"));
        reporter.Report("Source", "Op 2", new InvalidOperationException("2"));
        reporter.Report("Source", "Op 3", new InvalidOperationException("3"));

        var recent = reporter.Recent;
        Assert.Equal(3, recent[0].Id);
        Assert.Equal(2, recent[1].Id);
        Assert.Equal(1, recent[2].Id);
    }
}
