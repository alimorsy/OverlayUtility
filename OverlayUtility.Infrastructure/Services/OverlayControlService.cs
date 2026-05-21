using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Configuration;

namespace OverlayUtility.Infrastructure.Services;

public sealed class OverlayControlService : BackgroundService
{
    private readonly OverlayControlCoordinator _overlayControlCoordinator;
    private readonly IOptionsMonitor<OverlayBackgroundOptions> _options;
    private readonly ILogger<OverlayControlService> _logger;

    public OverlayControlService(
        OverlayControlCoordinator overlayControlCoordinator,
        IOptionsMonitor<OverlayBackgroundOptions> options,
        ILogger<OverlayControlService> logger)
    {
        _overlayControlCoordinator = overlayControlCoordinator;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Overlay control service started.");

        await _overlayControlCoordinator.InitializeAsync(stoppingToken);

        using var timer = new PeriodicTimer(_options.CurrentValue.OverlayRefreshInterval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await _overlayControlCoordinator.RefreshAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Overlay control service stopping.");
        }
    }
}
