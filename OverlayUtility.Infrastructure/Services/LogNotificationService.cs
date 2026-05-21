using Microsoft.Extensions.Logging;
using OverlayUtility.Core.Interfaces;

namespace OverlayUtility.Infrastructure.Services;

public sealed class LogNotificationService : INotificationService
{
    private readonly ILogger<LogNotificationService> _logger;

    public LogNotificationService(ILogger<LogNotificationService> logger)
    {
        _logger = logger;
    }

    public Task NotifyAsync(string title, string message, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _logger.LogInformation("Notification: {Title} - {Message}", title, message);
        return Task.CompletedTask;
    }
}
