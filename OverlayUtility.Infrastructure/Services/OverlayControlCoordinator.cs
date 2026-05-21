using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Services;

/// <summary>
/// Thin orchestrator that sequences widget mutations behind a semaphore and publishes
/// snapshots. Configuration state lives in <see cref="WidgetConfigurationRepository"/>,
/// provider refresh in <see cref="WidgetRefreshOrchestrator"/>, and snapshot building in
/// <see cref="WidgetSnapshotComposer"/>.
/// </summary>
public sealed class OverlayControlCoordinator : IOverlayCommandDispatcher, IDisposable
{
    private readonly WidgetConfigurationRepository _repository;
    private readonly WidgetRefreshOrchestrator _orchestrator;
    private readonly WidgetSnapshotComposer _composer;
    private readonly IOverlayStateStore _overlayStateStore;
    private readonly SemaphoreSlim _syncRoot = new(1, 1);

    private bool _disposed;

    public OverlayControlCoordinator(
        WidgetConfigurationRepository repository,
        WidgetRefreshOrchestrator orchestrator,
        WidgetSnapshotComposer composer,
        IOverlayStateStore overlayStateStore)
    {
        _repository = repository;
        _orchestrator = orchestrator;
        _composer = composer;
        _overlayStateStore = overlayStateStore;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _syncRoot.Dispose();
        _disposed = true;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        OverlayStateSnapshot? snapshotToPublish = null;
        await _syncRoot.WaitAsync(cancellationToken);
        try
        {
            await _repository.EnsureInitializedAsync(cancellationToken);
            await _orchestrator.RefreshAsync(GetEnabledConfigurations(), cancellationToken);
            snapshotToPublish = _composer.BuildSnapshot(_repository.Configurations, _repository.DisplayMode);
        }
        finally
        {
            _syncRoot.Release();
        }

        PublishAfterRelease(snapshotToPublish);
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        OverlayStateSnapshot? snapshotToPublish = null;
        await _syncRoot.WaitAsync(cancellationToken);
        try
        {
            await _repository.EnsureInitializedAsync(cancellationToken);
            await _orchestrator.RefreshAsync(GetEnabledConfigurations(), cancellationToken);
            snapshotToPublish = _composer.BuildSnapshot(_repository.Configurations, _repository.DisplayMode);
        }
        finally
        {
            _syncRoot.Release();
        }

        PublishAfterRelease(snapshotToPublish);
    }

    public async Task AddClockWidgetAsync(CancellationToken cancellationToken)
    {
        await ExecuteMutationAsync(
            async token =>
            {
                await _repository.EnsureInitializedAsync(token);
                await _repository.AddClockAsync(token);
                _orchestrator.InvalidateSchedules();
                await _orchestrator.RefreshAsync(GetEnabledConfigurations(), token);
                return _composer.BuildSnapshot(_repository.Configurations, _repository.DisplayMode);
            },
            cancellationToken);
    }

    public async Task UpsertWidgetAsync(WidgetConfiguration configuration, CancellationToken cancellationToken)
    {
        await ExecuteMutationAsync(
            async token =>
            {
                await _repository.EnsureInitializedAsync(token);
                await _repository.UpsertAsync(configuration, token);
                _orchestrator.InvalidateSchedules();
                await _orchestrator.RefreshAsync(GetEnabledConfigurations(), token);
                return _composer.BuildSnapshot(_repository.Configurations, _repository.DisplayMode);
            },
            cancellationToken);
    }

    public async Task MoveWidgetAsync(string widgetId, int targetIndex, CancellationToken cancellationToken)
    {
        await ExecuteMutationAsync(
            async token =>
            {
                await _repository.EnsureInitializedAsync(token);
                if (!await _repository.MoveAsync(widgetId, targetIndex, token))
                {
                    return null;
                }

                _orchestrator.InvalidateSchedules();
                await _orchestrator.RefreshAsync(GetEnabledConfigurations(), token);
                return _composer.BuildSnapshot(_repository.Configurations, _repository.DisplayMode);
            },
            cancellationToken);
    }

    public async Task RemoveWidgetAsync(string widgetId, CancellationToken cancellationToken)
    {
        await ExecuteMutationAsync(
            async token =>
            {
                await _repository.EnsureInitializedAsync(token);
                if (!await _repository.RemoveAsync(widgetId, token))
                {
                    return null;
                }

                _orchestrator.NotifyWidgetRemoved(widgetId);
                _orchestrator.InvalidateSchedules();
                await _orchestrator.RefreshAsync(GetEnabledConfigurations(), token);
                return _composer.BuildSnapshot(_repository.Configurations, _repository.DisplayMode);
            },
            cancellationToken);
    }

    public async Task ToggleCompactModeAsync(CancellationToken cancellationToken)
    {
        await ExecuteMutationAsync(
            async token =>
            {
                await _repository.EnsureInitializedAsync(token);
                await _repository.ToggleDisplayModeAsync(token);
                return _composer.BuildSnapshot(_repository.Configurations, _repository.DisplayMode);
            },
            cancellationToken);
    }

    public async Task RefreshNowAsync(CancellationToken cancellationToken)
    {
        await ExecuteMutationAsync(
            async token =>
            {
                await _repository.EnsureInitializedAsync(token);
                _orchestrator.InvalidateSchedules();
                await _orchestrator.RefreshAsync(GetEnabledConfigurations(), token);
                return _composer.BuildSnapshot(_repository.Configurations, _repository.DisplayMode);
            },
            cancellationToken);
    }

    private IReadOnlyList<WidgetConfiguration> GetEnabledConfigurations()
    {
        return _repository.Configurations
            .Where(configuration => configuration.Enabled)
            .ToArray();
    }

    private async Task ExecuteMutationAsync(
        Func<CancellationToken, Task<OverlayStateSnapshot?>> mutation,
        CancellationToken cancellationToken)
    {
        OverlayStateSnapshot? snapshotToPublish = null;
        await _syncRoot.WaitAsync(cancellationToken);
        try
        {
            snapshotToPublish = await mutation(cancellationToken);
        }
        finally
        {
            _syncRoot.Release();
        }

        // Publish OUTSIDE the critical section: a slow SnapshotChanged subscriber must not
        // block the next mutation. The volatile snapshot in the store is updated during
        // Publish so direct readers still see the latest state, but subscribers receive
        // the event on whatever thread they happened to be on without holding our lock.
        PublishAfterRelease(snapshotToPublish);
    }

    private void PublishAfterRelease(OverlayStateSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return;
        }

        _overlayStateStore.Publish(snapshot);
    }
}
