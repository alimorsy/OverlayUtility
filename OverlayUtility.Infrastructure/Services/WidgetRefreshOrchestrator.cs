using Microsoft.Extensions.Logging;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Widgets;

namespace OverlayUtility.Infrastructure.Services;

/// <summary>
/// Drives the <see cref="IWidgetProvider"/> refresh cycle with per-provider timeout and
/// error isolation. Stateless — providers own their own cache state internally.
/// </summary>
public sealed class WidgetRefreshOrchestrator
{
    // Per-provider refresh budget. If a provider's RefreshAsync exceeds this, it is logged as
    // a warning, the provider is skipped for this cycle, and the rest of the refresh loop
    // continues. Previously a hung provider would block the whole overlay refresh indefinitely.
    private static readonly TimeSpan ProviderRefreshTimeout = TimeSpan.FromSeconds(5);

    private readonly IReadOnlyList<IWidgetProvider> _providers;
    private readonly TimeProvider _timeProvider;
    private readonly IAppErrorReporter _errorReporter;
    private readonly ILogger<WidgetRefreshOrchestrator> _logger;

    public WidgetRefreshOrchestrator(
        IEnumerable<IWidgetProvider> widgetProviders,
        TimeProvider timeProvider,
        IAppErrorReporter errorReporter,
        ILogger<WidgetRefreshOrchestrator> logger)
    {
        _providers = widgetProviders.ToArray();
        _timeProvider = timeProvider;
        _errorReporter = errorReporter;
        _logger = logger;
    }

    public async Task RefreshAsync(
        IReadOnlyList<WidgetConfiguration> enabledConfigurations,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();

        foreach (var provider in _providers)
        {
            // Per-provider timeout: a hung HTTP call in one provider must not freeze the
            // overlay refresh for the others. WaitAsync wraps the provider task with a
            // linked token; on timeout it throws TaskCanceledException which we catch and
            // log, then move on to the next provider. OperationCanceledException from the
            // outer stopping token propagates so graceful shutdown still works.
            using var providerBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            providerBudget.CancelAfter(ProviderRefreshTimeout);

            try
            {
                await provider.RefreshAsync(enabledConfigurations, now, providerBudget.Token);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning(
                    "Widget provider {ProviderType} exceeded the {Timeout}s refresh budget; skipping for this cycle.",
                    provider.GetType().Name,
                    ProviderRefreshTimeout.TotalSeconds);
            }
            catch (Exception ex)
            {
                _errorReporter.Report(
                    source: "WidgetRefreshOrchestrator",
                    operation: $"Refresh widget provider '{provider.GetType().Name}'",
                    exception: ex,
                    severity: ErrorSeverity.Warning);
            }
        }
    }

    public void InvalidateSchedules()
    {
        foreach (var provider in _providers)
        {
            provider.InvalidateRefreshSchedule();
        }
    }

    public void NotifyWidgetRemoved(string widgetId)
    {
        foreach (var provider in _providers)
        {
            provider.OnWidgetRemoved(widgetId);
        }
    }
}
