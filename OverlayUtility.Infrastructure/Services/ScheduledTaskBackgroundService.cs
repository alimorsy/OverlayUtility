using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Infrastructure.Configuration;

namespace OverlayUtility.Infrastructure.Services;

public sealed class ScheduledTaskBackgroundService : BackgroundService
{
    private readonly IAppErrorReporter _errorReporter;
    private readonly IOptionsMonitor<OverlayBackgroundOptions> _options;
    private readonly IScheduledTaskScheduler _scheduledTaskScheduler;

    public ScheduledTaskBackgroundService(
        IScheduledTaskScheduler scheduledTaskScheduler,
        IOptionsMonitor<OverlayBackgroundOptions> options,
        IAppErrorReporter errorReporter)
    {
        _scheduledTaskScheduler = scheduledTaskScheduler;
        _options = options;
        _errorReporter = errorReporter;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _scheduledTaskScheduler.CheckAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _errorReporter.Report(
                    source: "ScheduledTaskBackgroundService",
                    operation: "Tick scheduled task scheduler",
                    exception: ex,
                    severity: ErrorSeverity.Error);
            }

            try
            {
                await Task.Delay(_options.CurrentValue.ScheduledTaskCheckInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
