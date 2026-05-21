namespace OverlayUtility.Core.Models;

public sealed record SettingsSnapshot(
    OverlayPreferences Preferences,
    IReadOnlyList<WidgetConfiguration> Widgets,
    IReadOnlyList<LaunchAction> LaunchActions,
    IReadOnlyList<Reminder> Reminders,
    IReadOnlyList<ReminderHistory> ReminderHistory,
    IReadOnlyList<TopicWatcher> TopicWatchers,
    IReadOnlyList<TopicWatcherResult> TopicWatcherResults,
    IReadOnlyList<HotkeyBinding> HotkeyBindings,
    bool HotkeysSupported,
    bool TraySupported,
    bool AudioMuteSupported,
    string AppDataDirectory);
