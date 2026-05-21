using Microsoft.Extensions.Logging;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Services;

public sealed class LaunchActionService : ILaunchActionService
{
    private readonly ILogger<LaunchActionService> _logger;
    private readonly INotificationService _notificationService;
    private readonly IProgramLauncher _programLauncher;
    private readonly ISettingsStore _settingsStore;

    public LaunchActionService(
        ISettingsStore settingsStore,
        IProgramLauncher programLauncher,
        INotificationService notificationService,
        ILogger<LaunchActionService> logger)
    {
        _settingsStore = settingsStore;
        _programLauncher = programLauncher;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<LaunchActionExecutionResult> ExecuteAsync(string actionId, CancellationToken cancellationToken)
    {
        var action = await _settingsStore.GetLaunchActionByIdAsync(actionId, cancellationToken);

        if (action is null)
        {
            return LaunchActionExecutionResult.Failed($"Action '{actionId}' was not found.", DateTimeOffset.UtcNow);
        }

        if (!action.Enabled)
        {
            return LaunchActionExecutionResult.Failed($"Action '{action.Label}' is disabled.", DateTimeOffset.UtcNow);
        }

        var result = await _programLauncher.LaunchAsync(action, cancellationToken);
        if (!result.Success)
        {
            _logger.LogWarning("Launch action {ActionId} failed: {Message}", action.Id, result.Message);
            await _notificationService.NotifyAsync(action.Label, result.Message, cancellationToken);
        }

        return result;
    }
}
