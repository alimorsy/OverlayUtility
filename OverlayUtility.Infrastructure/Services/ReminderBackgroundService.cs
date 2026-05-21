using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Infrastructure.Configuration;

namespace OverlayUtility.Infrastructure.Services;

public sealed class ReminderBackgroundService : BackgroundService
{
    private readonly IAppErrorReporter _errorReporter;
    private readonly IOptionsMonitor<OverlayBackgroundOptions> _options;
    private readonly IReminderScheduler _reminderScheduler;

    public ReminderBackgroundService(
        IReminderScheduler reminderScheduler,
        IOptionsMonitor<OverlayBackgroundOptions> options,
        IAppErrorReporter errorReporter)
    {
        _reminderScheduler = reminderScheduler;
        _options = options;
        _errorReporter = errorReporter;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _reminderScheduler.CheckAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // Never let a per-tick failure take down the background service. The reporter
                // surfaces the problem in the Diagnostics tab; the service keeps ticking so a
                // transient failure does not silently disable reminders for the whole session.
                _errorReporter.Report(
                    source: "ReminderBackgroundService",
                    operation: "Tick reminder scheduler",
                    exception: ex,
                    severity: ErrorSeverity.Error);
            }

            try
            {
                await Task.Delay(_options.CurrentValue.ReminderCheckInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
