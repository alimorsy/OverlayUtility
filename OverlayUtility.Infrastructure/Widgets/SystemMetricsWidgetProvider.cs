using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace OverlayUtility.Infrastructure.Widgets;

/// <summary>
/// CPU, memory, and combined system-health widgets. Shares a single
/// <see cref="SystemMetricsSnapshot"/> sample across all three widget kinds so the
/// <see cref="ISystemMetricsProvider"/> is only polled once per tick even when multiple
/// metric widgets are configured.
/// </summary>
public sealed class SystemMetricsWidgetProvider : IWidgetProvider
{
    private static readonly IReadOnlySet<OverlayWidgetKind> _handledKinds =
        new HashSet<OverlayWidgetKind>
        {
            OverlayWidgetKind.CpuUsage,
            OverlayWidgetKind.MemoryUsage,
            OverlayWidgetKind.SystemHealth,
        };

    private readonly IAppErrorReporter _errorReporter;
    private readonly ISystemMetricsProvider _systemMetricsProvider;
    private SystemMetricsSnapshot? _lastSnapshot;
    private DateTimeOffset _nextRefreshUtc = DateTimeOffset.MinValue;

    public SystemMetricsWidgetProvider(
        ISystemMetricsProvider systemMetricsProvider,
        IAppErrorReporter errorReporter)
    {
        _systemMetricsProvider = systemMetricsProvider;
        _errorReporter = errorReporter;
    }

    public IReadOnlySet<OverlayWidgetKind> HandledKinds => _handledKinds;

    public async Task RefreshAsync(
        IReadOnlyList<WidgetConfiguration> enabledConfigurations,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var metricConfigurations = enabledConfigurations
            .Where(configuration => _handledKinds.Contains(configuration.Kind))
            .ToArray();

        if (metricConfigurations.Length == 0)
        {
            _lastSnapshot = null;
            _nextRefreshUtc = DateTimeOffset.MinValue;
            return;
        }

        if (_lastSnapshot is not null && now < _nextRefreshUtc)
        {
            return;
        }

        _lastSnapshot = await SafeGetMetricsSnapshotAsync(cancellationToken);
        var minimumPollInterval = Math.Max(1, metricConfigurations.Min(configuration => configuration.PollIntervalSeconds));
        _nextRefreshUtc = now.AddSeconds(minimumPollInterval);
    }

    public OverlayWidget Build(WidgetConfiguration configuration)
    {
        return configuration.Kind switch
        {
            OverlayWidgetKind.CpuUsage => BuildCpu(configuration),
            OverlayWidgetKind.MemoryUsage => BuildMemory(configuration),
            OverlayWidgetKind.SystemHealth => BuildSystemHealth(configuration),
            _ => throw new InvalidOperationException($"Unsupported kind for SystemMetricsWidgetProvider: {configuration.Kind}"),
        };
    }

    public void OnWidgetRemoved(string widgetId)
    {
    }

    public void InvalidateRefreshSchedule()
    {
        _nextRefreshUtc = DateTimeOffset.MinValue;
    }

    private OverlayWidget BuildCpu(WidgetConfiguration configuration)
    {
        var cpuPercent = _lastSnapshot?.CpuUsagePercent ?? 0;
        var cpuText = _lastSnapshot is null ? "--" : $"{cpuPercent:0}%";
        var tone = WidgetLayoutBuilder.GetUsageTone(cpuPercent);

        return new OverlayWidget(
            Id: configuration.Id,
            Kind: configuration.Kind,
            Order: configuration.SortOrder,
            Title: configuration.DisplayName,
            State: _lastSnapshot is null ? WidgetFetchState.Loading : WidgetFetchState.Success,
            LastUpdatedUtc: _lastSnapshot?.CapturedAtUtc,
            StandardLayout: _lastSnapshot is null
                ? WidgetLayoutBuilder.BuildStandardLayout("CPU LOAD", cpuText, "Sampling…")
                : WidgetLayoutBuilder.BuildStandardLayoutWithProgress("CPU LOAD", cpuText, cpuPercent / 100d, tone),
            CompactLayout: WidgetLayoutBuilder.BuildCompactLayout("CPU", cpuText));
    }

    private OverlayWidget BuildMemory(WidgetConfiguration configuration)
    {
        var ramPercent = _lastSnapshot?.MemoryUsagePercent ?? 0;
        var ramText = _lastSnapshot is null ? "--" : $"{ramPercent:0}%";
        var tone = WidgetLayoutBuilder.GetUsageTone(ramPercent);

        return new OverlayWidget(
            Id: configuration.Id,
            Kind: configuration.Kind,
            Order: configuration.SortOrder,
            Title: configuration.DisplayName,
            State: _lastSnapshot is null ? WidgetFetchState.Loading : WidgetFetchState.Success,
            LastUpdatedUtc: _lastSnapshot?.CapturedAtUtc,
            StandardLayout: _lastSnapshot is null
                ? WidgetLayoutBuilder.BuildStandardLayout("MEMORY", ramText, "Sampling…")
                : WidgetLayoutBuilder.BuildStandardLayoutWithProgress("MEMORY", ramText, ramPercent / 100d, tone),
            CompactLayout: WidgetLayoutBuilder.BuildCompactLayout("RAM", ramText));
    }

    private OverlayWidget BuildSystemHealth(WidgetConfiguration configuration)
    {
        var cpuPercent = _lastSnapshot?.CpuUsagePercent ?? 0;
        var ramPercent = _lastSnapshot?.MemoryUsagePercent ?? 0;
        var cpuText = _lastSnapshot is null ? "--" : $"{cpuPercent:0}%";
        var ramText = _lastSnapshot is null ? "--" : $"{ramPercent:0}%";
        var cpuTone = WidgetLayoutBuilder.GetUsageTone(cpuPercent);
        var ramTone = WidgetLayoutBuilder.GetUsageTone(ramPercent);

        // SystemHealth is the one widget that carries two values instead of one.
        // Rather than cram them into a single "Value" tier (which fights the
        // three-tier rule), we render a pair of mini rows: each row is a short
        // label + percentage + a dedicated progress rail. Compact mode compresses
        // both into a single SYS / CPU / RAM line.
        return new OverlayWidget(
            Id: configuration.Id,
            Kind: configuration.Kind,
            Order: configuration.SortOrder,
            Title: configuration.DisplayName,
            State: _lastSnapshot is null ? WidgetFetchState.Loading : WidgetFetchState.Success,
            LastUpdatedUtc: _lastSnapshot?.CapturedAtUtc,
            StandardLayout: new OverlayWidgetLayout(
            [
                new OverlayWidgetRow([new OverlayWidgetTextComponent("SYSTEM", OverlayWidgetTextRole.Label)]),
                new OverlayWidgetRow(
                [
                    new OverlayWidgetTextComponent($"CPU  {cpuText}", OverlayWidgetTextRole.Value),
                ]),
                new OverlayWidgetRow([new OverlayWidgetProgressComponent(cpuPercent / 100d, cpuTone)]),
                new OverlayWidgetRow(
                [
                    new OverlayWidgetTextComponent($"RAM  {ramText}", OverlayWidgetTextRole.Value),
                ]),
                new OverlayWidgetRow([new OverlayWidgetProgressComponent(ramPercent / 100d, ramTone)]),
            ]),
            CompactLayout: new OverlayWidgetLayout(
            [
                new OverlayWidgetRow([new OverlayWidgetTextComponent("SYS", OverlayWidgetTextRole.Label)]),
                new OverlayWidgetRow([new OverlayWidgetTextComponent($"C {cpuText}", OverlayWidgetTextRole.Value)]),
                new OverlayWidgetRow([new OverlayWidgetTextComponent($"R {ramText}", OverlayWidgetTextRole.Value)]),
            ]));
    }

    private async Task<SystemMetricsSnapshot> SafeGetMetricsSnapshotAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _systemMetricsProvider.GetSnapshotAsync(cancellationToken);
        }
        // Narrow to the known-transient perf counter / WMI failure families. Anything
        // outside this list indicates a bug in our own code or an unexpected system state
        // and should not be silently translated to "0 CPU, 0 RAM".
        catch (Exception ex) when (ex is Win32Exception
            or ExternalException
            or InvalidOperationException
            or UnauthorizedAccessException
            or System.IO.IOException)
        {
            _errorReporter.Report(
                source: nameof(SystemMetricsWidgetProvider),
                operation: "Sample system metrics",
                exception: ex,
                severity: ErrorSeverity.Information,
                message: "System metrics are transiently unavailable; displaying zeros.");
            return new SystemMetricsSnapshot(DateTimeOffset.UtcNow, 0, 0);
        }
    }
}
