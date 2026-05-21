using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Infrastructure.Configuration;

namespace OverlayUtility.Infrastructure.Services;

public sealed class TopicWatcherBackgroundService : BackgroundService
{
    private readonly IAppErrorReporter _errorReporter;
    private readonly IOptionsMonitor<OverlayBackgroundOptions> _options;
    private readonly ITopicWatcherService _topicWatcherService;

    public TopicWatcherBackgroundService(
        ITopicWatcherService topicWatcherService,
        IOptionsMonitor<OverlayBackgroundOptions> options,
        IAppErrorReporter errorReporter)
    {
        _topicWatcherService = topicWatcherService;
        _options = options;
        _errorReporter = errorReporter;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _topicWatcherService.CheckAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _errorReporter.Report(
                    source: "TopicWatcherBackgroundService",
                    operation: "Tick topic watcher service",
                    exception: ex,
                    severity: ErrorSeverity.Error);
            }

            try
            {
                await Task.Delay(_options.CurrentValue.TopicWatcherCheckInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
