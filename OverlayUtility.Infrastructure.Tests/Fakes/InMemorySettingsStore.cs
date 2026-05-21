using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Tests.Fakes;

/// <summary>
/// Dictionary-backed test double for <see cref="ISettingsStore"/>. Replaces the seven
/// pre-Dapper in-memory repository stubs that previously lived inline in each test file.
/// Validation rules (e.g. hotkey gesture uniqueness) are intentionally not enforced here —
/// those tests run against the real <see cref="Services.SqliteSettingsStore"/> implementation.
/// </summary>
public sealed class InMemorySettingsStore : ISettingsStore
{
    private OverlayPreferences? _preferences;
    private readonly List<WidgetConfiguration> _widgets = new();
    private readonly List<LaunchAction> _launchActions = new();
    private readonly List<HotkeyBinding> _hotkeyBindings = new();
    private readonly List<Reminder> _reminders = new();
    private readonly List<TopicWatcher> _topicWatchers = new();
    private readonly List<ScheduledTaskDefinition> _scheduledTasks = new();
    private readonly IRunHistoryStore _runHistoryStore;

    public InMemorySettingsStore(IRunHistoryStore? runHistoryStore = null)
    {
        _runHistoryStore = runHistoryStore ?? new InMemoryRunHistoryStore();
    }

    public InMemorySettingsStore SeedWidgets(params WidgetConfiguration[] widgets)
    {
        _widgets.AddRange(widgets);
        return this;
    }

    public InMemorySettingsStore SeedLaunchActions(params LaunchAction[] actions)
    {
        _launchActions.AddRange(actions);
        return this;
    }

    public InMemorySettingsStore SeedHotkeyBindings(params HotkeyBinding[] bindings)
    {
        _hotkeyBindings.AddRange(bindings);
        return this;
    }

    public InMemorySettingsStore SeedReminders(params Reminder[] reminders)
    {
        _reminders.AddRange(reminders);
        return this;
    }

    public InMemorySettingsStore SeedTopicWatchers(params TopicWatcher[] watchers)
    {
        _topicWatchers.AddRange(watchers);
        return this;
    }

    public InMemorySettingsStore SeedScheduledTasks(params ScheduledTaskDefinition[] tasks)
    {
        _scheduledTasks.AddRange(tasks);
        return this;
    }

    public Task<OverlayPreferences> LoadPreferencesAsync(CancellationToken cancellationToken)
        => Task.FromResult(_preferences ?? OverlayPreferences.Default());

    public Task<bool> PreferencesExistAsync(CancellationToken cancellationToken)
        => Task.FromResult(_preferences is not null);

    public Task SavePreferencesAsync(OverlayPreferences preferences, CancellationToken cancellationToken)
    {
        _preferences = preferences;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<WidgetConfiguration>> GetWidgetsAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<WidgetConfiguration>>(
            _widgets.OrderBy(item => item.SortOrder).ToList());

    public Task UpsertWidgetAsync(WidgetConfiguration configuration, CancellationToken cancellationToken)
    {
        Replace(_widgets, configuration, item => item.Id == configuration.Id);
        return Task.CompletedTask;
    }

    public Task UpsertWidgetsAsync(IReadOnlyList<WidgetConfiguration> configurations, CancellationToken cancellationToken)
    {
        foreach (var configuration in configurations)
        {
            Replace(_widgets, configuration, item => item.Id == configuration.Id);
        }
        return Task.CompletedTask;
    }

    public Task DeleteWidgetAsync(string id, CancellationToken cancellationToken)
    {
        _widgets.RemoveAll(item => item.Id == id);
        return Task.CompletedTask;
    }

    public Task DeleteAndReindexWidgetsAsync(
        string idToDelete,
        IReadOnlyList<WidgetConfiguration> reindexedSiblings,
        CancellationToken cancellationToken)
    {
        _widgets.RemoveAll(item => item.Id == idToDelete);
        foreach (var sibling in reindexedSiblings)
        {
            Replace(_widgets, sibling, item => item.Id == sibling.Id);
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LaunchAction>> GetLaunchActionsAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<LaunchAction>>(_launchActions.ToList());

    public Task<LaunchAction?> GetLaunchActionByIdAsync(string id, CancellationToken cancellationToken)
        => Task.FromResult(_launchActions.FirstOrDefault(item => item.Id == id));

    public Task UpsertLaunchActionAsync(LaunchAction action, CancellationToken cancellationToken)
    {
        Replace(_launchActions, action, item => item.Id == action.Id);
        return Task.CompletedTask;
    }

    public Task DeleteLaunchActionAsync(string id, CancellationToken cancellationToken)
    {
        _launchActions.RemoveAll(item => item.Id == id);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<HotkeyBinding>> GetHotkeyBindingsAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<HotkeyBinding>>(_hotkeyBindings.ToList());

    public Task UpsertHotkeyBindingAsync(HotkeyBinding binding, CancellationToken cancellationToken)
    {
        Replace(_hotkeyBindings, binding, item => item.Id == binding.Id);
        return Task.CompletedTask;
    }

    public Task DeleteHotkeyBindingAsync(string id, CancellationToken cancellationToken)
    {
        _hotkeyBindings.RemoveAll(item => item.Id == id);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Reminder>> GetRemindersAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Reminder>>(_reminders.ToList());

    public Task UpsertReminderAsync(Reminder reminder, CancellationToken cancellationToken)
    {
        Replace(_reminders, reminder, item => item.Id == reminder.Id);
        return Task.CompletedTask;
    }

    public Task DeleteReminderAsync(string id, CancellationToken cancellationToken)
    {
        _reminders.RemoveAll(item => item.Id == id);
        return Task.CompletedTask;
    }

    public Task<bool> TryCommitReminderFireAsync(
        Reminder reminder,
        DateTimeOffset? expectedLastFiredAtUtc,
        CancellationToken cancellationToken)
    {
        // Mirrors the SQL precondition: only commit if the currently-stored LastFiredAtUtc
        // still matches the value the scheduler saw. A concurrent fire from another tick
        // would have bumped it and this call returns false.
        var existing = _reminders.FirstOrDefault(item => item.Id == reminder.Id);
        if (existing is null)
        {
            return Task.FromResult(false);
        }

        if (existing.LastFiredAtUtc != expectedLastFiredAtUtc)
        {
            return Task.FromResult(false);
        }

        Replace(_reminders, reminder, item => item.Id == reminder.Id);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<TopicWatcher>> GetTopicWatchersAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<TopicWatcher>>(_topicWatchers.ToList());

    public Task UpsertTopicWatcherAsync(TopicWatcher watcher, CancellationToken cancellationToken)
    {
        Replace(_topicWatchers, watcher, item => item.Id == watcher.Id);
        return Task.CompletedTask;
    }

    public Task DeleteTopicWatcherAsync(string id, CancellationToken cancellationToken)
    {
        _topicWatchers.RemoveAll(item => item.Id == id);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ScheduledTaskDefinition>> GetScheduledTasksAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<ScheduledTaskDefinition>>(_scheduledTasks.ToList());

    public Task UpsertScheduledTaskAsync(ScheduledTaskDefinition definition, CancellationToken cancellationToken)
    {
        Replace(_scheduledTasks, definition, item => item.Id == definition.Id);
        return Task.CompletedTask;
    }

    public Task DeleteScheduledTaskAsync(string id, CancellationToken cancellationToken)
    {
        _scheduledTasks.RemoveAll(item => item.Id == id);
        return Task.CompletedTask;
    }

    public async Task<SettingsSnapshot> LoadSnapshotAsync(CancellationToken cancellationToken)
    {
        var preferences = await LoadPreferencesAsync(cancellationToken);
        var reminderHistory = await _runHistoryStore.GetReminderHistoryAsync(cancellationToken);
        var topicWatcherResults = await _runHistoryStore.GetAllTopicWatcherResultsAsync(cancellationToken);

        return new SettingsSnapshot(
            Preferences: preferences,
            Widgets: _widgets.OrderBy(item => item.SortOrder).ToList(),
            LaunchActions: _launchActions.ToList(),
            Reminders: _reminders.ToList(),
            ReminderHistory: reminderHistory,
            TopicWatchers: _topicWatchers.ToList(),
            TopicWatcherResults: topicWatcherResults,
            HotkeyBindings: _hotkeyBindings.ToList(),
            HotkeysSupported: false,
            TraySupported: false,
            AudioMuteSupported: false,
            AppDataDirectory: string.Empty);
    }

    private static void Replace<T>(List<T> list, T item, Predicate<T> matches)
    {
        var index = list.FindIndex(matches);
        if (index >= 0)
        {
            list[index] = item;
        }
        else
        {
            list.Add(item);
        }
    }
}
