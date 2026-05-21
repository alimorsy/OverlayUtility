using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Services;

/// <summary>
/// Owns the in-memory widget configuration list, display mode, and all persistence
/// operations against <see cref="ISettingsStore"/>. Callers must provide external
/// synchronization — the coordinator's semaphore gates all access.
/// </summary>
public sealed class WidgetConfigurationRepository
{
    private readonly ISettingsStore _settingsStore;

    private List<WidgetConfiguration> _configurations = new();
    private OverlayWidgetDisplayMode _displayMode = OverlayWidgetDisplayMode.Standard;
    private bool _isInitialized;

    public WidgetConfigurationRepository(ISettingsStore settingsStore)
    {
        _settingsStore = settingsStore;
    }

    public IReadOnlyList<WidgetConfiguration> Configurations => _configurations;

    public OverlayWidgetDisplayMode DisplayMode => _displayMode;

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        if (_isInitialized)
        {
            return;
        }

        var preferences = await _settingsStore.LoadPreferencesAsync(cancellationToken);
        _displayMode = preferences.DisplayMode;
        _configurations = (await _settingsStore.GetWidgetsAsync(cancellationToken))
            .OrderBy(configuration => configuration.SortOrder)
            .ToList();

        _isInitialized = true;
    }

    public int GetNextClockIndex()
    {
        return _configurations.Count(configuration => configuration.Kind == OverlayWidgetKind.Clock) + 1;
    }

    public async Task AddClockAsync(CancellationToken cancellationToken)
    {
        var previous = _configurations.ToDictionary(item => item.Id, item => item);
        var nextOrder = _configurations.Count == 0 ? 0 : _configurations.Max(configuration => configuration.SortOrder) + 1;
        var configuration = WidgetConfiguration.CreateDefault(
            id: Guid.NewGuid().ToString("N"),
            kind: OverlayWidgetKind.Clock,
            displayName: $"Clock {GetNextClockIndex()}",
            sortOrder: nextOrder,
            pollIntervalSeconds: 1);

        _configurations.Add(configuration);
        await PersistChangesAsync(previous, cancellationToken);
    }

    public async Task UpsertAsync(WidgetConfiguration configuration, CancellationToken cancellationToken)
    {
        // Snapshot taken BEFORE mutation so we can roll back in-memory state if the
        // persist step throws. Previously this method mutated _configurations with no
        // way to undo the change on failure, which meant a transient SQLite error
        // would leave the coordinator's view of the widget list desynced from the
        // authoritative store until the next full reload.
        var snapshotBeforeMutation = _configurations.ToList();

        var existingIndex = _configurations.FindIndex(item => item.Id == configuration.Id);
        if (existingIndex >= 0)
        {
            _configurations[existingIndex] = configuration;
        }
        else
        {
            // Use the caller's SortOrder verbatim. Previously this method unilaterally
            // rewrote new-widget SortOrder to Max+1, which caused new widgets added
            // anywhere other than the end of the list to teleport to the end after
            // save — users read that as "save broke". The subsequent stable re-sort
            // + reindex below normalizes any ties the caller's SortOrder collides with.
            _configurations.Add(configuration);
        }

        _configurations = _configurations
            .OrderBy(item => item.SortOrder)
            .Select((item, index) => item with { SortOrder = index })
            .ToList();

        try
        {
            var previous = snapshotBeforeMutation.ToDictionary(item => item.Id, item => item);
            await PersistChangesAsync(previous, cancellationToken);
        }
        catch
        {
            _configurations = snapshotBeforeMutation;
            throw;
        }
    }

    /// <returns><see langword="true"/> if the widget was moved; <see langword="false"/> if the widget was not found or already at the target index.</returns>
    public async Task<bool> MoveAsync(string widgetId, int targetIndex, CancellationToken cancellationToken)
    {
        var ordered = _configurations.OrderBy(configuration => configuration.SortOrder).ToList();
        var currentIndex = ordered.FindIndex(configuration => configuration.Id == widgetId);
        if (currentIndex < 0)
        {
            return false;
        }

        var boundedTargetIndex = Math.Clamp(targetIndex, 0, ordered.Count - 1);
        if (currentIndex == boundedTargetIndex)
        {
            return false;
        }

        var previous = _configurations.ToDictionary(item => item.Id, item => item);

        var moved = ordered[currentIndex];
        ordered.RemoveAt(currentIndex);
        ordered.Insert(boundedTargetIndex, moved);

        for (var index = 0; index < ordered.Count; index++)
        {
            ordered[index] = ordered[index] with { SortOrder = index };
        }

        _configurations = ordered;
        await PersistChangesAsync(previous, cancellationToken);
        return true;
    }

    /// <returns><see langword="true"/> if the widget was removed; <see langword="false"/> if the widget was not found.</returns>
    public async Task<bool> RemoveAsync(string widgetId, CancellationToken cancellationToken)
    {
        if (!_configurations.Any(item => item.Id == widgetId))
        {
            // Not in our in-memory list. Either never persisted (draft removed
            // before save) or already gone from a previous removal. No-op.
            return false;
        }

        var snapshotBeforeMutation = _configurations.ToList();

        // Compute the reindexed sibling list in memory. Siblings whose SortOrder
        // changes need to be written back; unchanged siblings are skipped via the
        // diff below to keep the transaction minimal.
        var remainingSiblings = _configurations
            .Where(configuration => configuration.Id != widgetId)
            .OrderBy(configuration => configuration.SortOrder)
            .Select((item, index) => item with { SortOrder = index })
            .ToList();

        var previousById = snapshotBeforeMutation.ToDictionary(item => item.Id, item => item);
        var reindexedChanges = remainingSiblings
            .Where(sibling => !previousById.TryGetValue(sibling.Id, out var before) || before != sibling)
            .ToList();

        try
        {
            // Single transaction: DELETE + sibling reindex share one connection and
            // rollback atomically. Previously the DELETE committed on its own and a
            // failed reindex left the DB with the row gone but siblings un-reindexed,
            // which the next in-memory load would silently tolerate but was visibly
            // wrong to anyone inspecting the file externally.
            await _settingsStore.DeleteAndReindexWidgetsAsync(widgetId, reindexedChanges, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The transaction rolled back cleanly, so _configurations is still the
            // pre-mutation snapshot (we never touched it). Surface the error to the
            // caller without also resyncing from the store — the store matches our
            // in-memory state already.
            throw new InvalidOperationException($"Failed to remove widget '{widgetId}'.", ex);
        }

        _configurations = remainingSiblings;
        return true;
    }

    public async Task ToggleDisplayModeAsync(CancellationToken cancellationToken)
    {
        _displayMode = _displayMode == OverlayWidgetDisplayMode.Standard
            ? OverlayWidgetDisplayMode.Compact
            : OverlayWidgetDisplayMode.Standard;

        var preferences = await _settingsStore.LoadPreferencesAsync(cancellationToken);
        await _settingsStore.SavePreferencesAsync(preferences with { DisplayMode = _displayMode }, cancellationToken);
    }

    /// <summary>
    /// Batch-persists configurations whose serialized value differs from the previous snapshot.
    /// Unchanged rows are skipped entirely, and the remainder go through a single transaction.
    /// </summary>
    private async Task PersistChangesAsync(
        IReadOnlyDictionary<string, WidgetConfiguration> previous,
        CancellationToken cancellationToken)
    {
        var changed = new List<WidgetConfiguration>();
        foreach (var configuration in _configurations)
        {
            if (!previous.TryGetValue(configuration.Id, out var before) || before != configuration)
            {
                changed.Add(configuration);
            }
        }

        if (changed.Count == 0)
        {
            return;
        }

        await _settingsStore.UpsertWidgetsAsync(changed, cancellationToken);
    }
}
