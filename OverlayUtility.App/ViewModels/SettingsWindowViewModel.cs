using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OverlayUtility.App.Services;
using OverlayUtility.App.Styling;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.Collections.ObjectModel;

namespace OverlayUtility.App.ViewModels;

public sealed partial class SettingsWindowViewModel : ObservableObject
{
    private const string ErrorSource = "SettingsWindow";

    private readonly IOverlayCommandDispatcher _overlayCommandDispatcher;
    private readonly IOverlayWindowService _overlayWindowService;
    private readonly IOverlayThemeService _overlayThemeService;
    private readonly IProgramLauncher _programLauncher;
    private readonly ISettingsStore _settingsStore;
    private readonly IAppErrorReporter _errorReporter;
    private string _appDataDirectory = string.Empty;
    private string _selectedThemeDescription = string.Empty;
    private string _statusMessage = "Ready.";
    private bool _audioMuteSupported;
    private bool _hotkeysSupported;
    private OverlayThemeOption? _selectedThemeOption;
    private bool _traySupported;

    public SettingsWindowViewModel(
        ISettingsStore settingsStore,
        IOverlayCommandDispatcher overlayCommandDispatcher,
        IOverlayWindowService overlayWindowService,
        IProgramLauncher programLauncher,
        IOverlayThemeService overlayThemeService,
        IAppErrorReporter errorReporter,
        ErrorLogViewModel errorLog)
    {
        _settingsStore = settingsStore;
        _overlayCommandDispatcher = overlayCommandDispatcher;
        _overlayWindowService = overlayWindowService;
        _programLauncher = programLauncher;
        _overlayThemeService = overlayThemeService;
        _errorReporter = errorReporter;
        ErrorLog = errorLog;

        Widgets = new ObservableCollection<WidgetConfigurationEditorViewModel>();
        LaunchActions = new ObservableCollection<LaunchActionEditorViewModel>();
        Reminders = new ObservableCollection<ReminderEditorViewModel>();
        TopicWatchers = new ObservableCollection<TopicWatcherEditorViewModel>();
        HotkeyBindings = new ObservableCollection<HotkeyBindingEditorViewModel>();
        ReminderHistoryEntries = new ObservableCollection<string>();
        TopicWatcherResultEntries = new ObservableCollection<string>();

        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        ApplyThemeCommand = new AsyncRelayCommand(ApplyThemeAsync);
        ShowOverlayCommand = new RelayCommand(_overlayWindowService.ShowOverlay);
        HideOverlayCommand = new RelayCommand(_overlayWindowService.HideOverlay);
        CloseSettingsCommand = new RelayCommand(_overlayWindowService.HideSettings);
        AddClockWidgetCommand = new AsyncRelayCommand(() => AddWidgetAsync(OverlayWidgetKind.Clock, "Clock", pollIntervalSeconds: 1));
        AddSystemHealthWidgetCommand = new AsyncRelayCommand(() => AddWidgetAsync(OverlayWidgetKind.SystemHealth, "System", pollIntervalSeconds: 3));
        AddInternetWidgetCommand = new AsyncRelayCommand(() => AddWidgetAsync(OverlayWidgetKind.InternetHealth, "Internet", payload: new InternetWidgetPayload("https://www.cloudflare.com/cdn-cgi/trace"), pollIntervalSeconds: 10));
        AddAiChatWidgetCommand = new AsyncRelayCommand(() => AddWidgetAsync(OverlayWidgetKind.AiChat, "AI Assistant", pollIntervalSeconds: 300));
        AddUsdEgpWidgetCommand = new AsyncRelayCommand(() => AddWidgetAsync(OverlayWidgetKind.FxRate, "USD/EGP", payload: new MarketWidgetPayload("USD:EGP", "EGP", "er-api"), pollIntervalSeconds: 60));
        AddGoldWidgetCommand = new AsyncRelayCommand(() => AddWidgetAsync(OverlayWidgetKind.GoldRate, "Gold/EGP", payload: new MarketWidgetPayload("XAU:EGP", "EGP", "gold-api"), pollIntervalSeconds: 120));
        AddStockWidgetCommand = new AsyncRelayCommand(() => AddWidgetAsync(OverlayWidgetKind.StockPrice, "AAPL", payload: new MarketWidgetPayload("aapl.us", "USD", "stooq"), pollIntervalSeconds: 120));
        AddCryptoWidgetCommand = new AsyncRelayCommand(() => AddWidgetAsync(OverlayWidgetKind.CryptoPrice, "BTC/USD", payload: new MarketWidgetPayload("bitcoin:usd", "USD", "coingecko"), pollIntervalSeconds: 60));
        AddActionWidgetCommand = new AsyncRelayCommand(() => AddWidgetAsync(OverlayWidgetKind.LaunchAction, "Action", payload: new LaunchActionWidgetPayload("open-localappdata-default"), pollIntervalSeconds: 60));
        AddLaunchActionCommand = new RelayCommand(AddLaunchAction);
        AddReminderCommand = new RelayCommand(AddReminder);
        AddTopicWatcherCommand = new RelayCommand(AddTopicWatcher);
        AddHotkeyCommand = new RelayCommand(AddHotkeyBinding);

        ThemeOptions = OverlayThemeCatalog.Options;
        SelectedThemeOption = ThemeOptions.FirstOrDefault(option => option.Theme == _overlayThemeService.CurrentTheme);
    }

    public ErrorLogViewModel ErrorLog { get; }

    public ObservableCollection<WidgetConfigurationEditorViewModel> Widgets { get; }

    public ObservableCollection<LaunchActionEditorViewModel> LaunchActions { get; }

    public ObservableCollection<ReminderEditorViewModel> Reminders { get; }

    public ObservableCollection<TopicWatcherEditorViewModel> TopicWatchers { get; }

    public ObservableCollection<HotkeyBindingEditorViewModel> HotkeyBindings { get; }

    public ObservableCollection<string> ReminderHistoryEntries { get; }

    public ObservableCollection<string> TopicWatcherResultEntries { get; }

    public IReadOnlyList<OverlayThemeOption> ThemeOptions { get; }

    public IAsyncRelayCommand RefreshCommand { get; }

    public IAsyncRelayCommand ApplyThemeCommand { get; }

    public IRelayCommand ShowOverlayCommand { get; }

    public IRelayCommand HideOverlayCommand { get; }

    public IRelayCommand CloseSettingsCommand { get; }

    public IAsyncRelayCommand AddClockWidgetCommand { get; }

    public IAsyncRelayCommand AddSystemHealthWidgetCommand { get; }

    public IAsyncRelayCommand AddInternetWidgetCommand { get; }

    public IAsyncRelayCommand AddAiChatWidgetCommand { get; }

    public IAsyncRelayCommand AddUsdEgpWidgetCommand { get; }

    public IAsyncRelayCommand AddGoldWidgetCommand { get; }

    public IAsyncRelayCommand AddStockWidgetCommand { get; }

    public IAsyncRelayCommand AddCryptoWidgetCommand { get; }

    public IAsyncRelayCommand AddActionWidgetCommand { get; }

    public IRelayCommand AddLaunchActionCommand { get; }

    public IRelayCommand AddReminderCommand { get; }

    public IRelayCommand AddTopicWatcherCommand { get; }

    public IRelayCommand AddHotkeyCommand { get; }

    public string AppDataDirectory
    {
        get => _appDataDirectory;
        private set => SetProperty(ref _appDataDirectory, value);
    }

    public bool HotkeysSupported
    {
        get => _hotkeysSupported;
        private set => SetProperty(ref _hotkeysSupported, value);
    }

    public bool TraySupported
    {
        get => _traySupported;
        private set => SetProperty(ref _traySupported, value);
    }

    public bool AudioMuteSupported
    {
        get => _audioMuteSupported;
        private set => SetProperty(ref _audioMuteSupported, value);
    }

    public OverlayThemeOption? SelectedThemeOption
    {
        get => _selectedThemeOption;
        set
        {
            if (SetProperty(ref _selectedThemeOption, value))
            {
                SelectedThemeDescription = value?.Description ?? string.Empty;
            }
        }
    }

    public string SelectedThemeDescription
    {
        get => _selectedThemeDescription;
        private set => SetProperty(ref _selectedThemeDescription, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public async Task LoadAsync()
    {
        SettingsSnapshot snapshot;
        try
        {
            snapshot = await _settingsStore.LoadSnapshotAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, "Load settings snapshot", ex);
            StatusMessage = $"Failed to load settings: {ex.Message}";
            return;
        }

        AppDataDirectory = snapshot.AppDataDirectory;
        HotkeysSupported = snapshot.HotkeysSupported;
        TraySupported = snapshot.TraySupported;
        AudioMuteSupported = snapshot.AudioMuteSupported;
        SelectedThemeOption = ThemeOptions.FirstOrDefault(option => option.Theme == snapshot.Preferences.Theme)
            ?? ThemeOptions[0];

        // Each section reconciles independently. A failure in one section must not strand the
        // others with stale data — that was the old monolithic try/catch's worst bug.
        RefreshSection(
            "Widgets",
            () =>
            {
                ReconcileById(
                    Widgets,
                    snapshot.Widgets.OrderBy(item => item.SortOrder).ToList(),
                    editor => editor.Id,
                    configuration => configuration.Id,
                    configuration => new WidgetConfigurationEditorViewModel(
                        configuration,
                        SaveWidgetAsync,
                        DeleteWidgetAsync,
                        MoveWidgetUpAsync,
                        MoveWidgetDownAsync));
                UpdateWidgetReorderState();
            });

        RefreshSection(
            "Launch actions",
            () => ReconcileById(
                LaunchActions,
                snapshot.LaunchActions.OrderBy(item => item.Label).ToList(),
                editor => editor.Id,
                action => action.Id,
                action => new LaunchActionEditorViewModel(action, SaveLaunchActionAsync, DeleteLaunchActionAsync, RunLaunchActionAsync)));

        RefreshSection(
            "Reminders",
            () => ReconcileById(
                Reminders,
                snapshot.Reminders.OrderBy(item => item.DueAtUtc).ToList(),
                editor => editor.Id,
                reminder => reminder.Id,
                reminder => new ReminderEditorViewModel(reminder, SaveReminderAsync, DeleteReminderAsync)));

        RefreshSection(
            "Topic watchers",
            () => ReconcileById(
                TopicWatchers,
                snapshot.TopicWatchers.OrderBy(item => item.Name).ToList(),
                editor => editor.Id,
                watcher => watcher.Id,
                watcher => new TopicWatcherEditorViewModel(watcher, SaveTopicWatcherAsync, DeleteTopicWatcherAsync)));

        RefreshSection(
            "Hotkey bindings",
            () => ReconcileById(
                HotkeyBindings,
                snapshot.HotkeyBindings.OrderBy(item => item.Gesture).ToList(),
                editor => editor.Id,
                binding => binding.Id,
                binding => new HotkeyBindingEditorViewModel(binding, SaveHotkeyBindingAsync, DeleteHotkeyBindingAsync)));

        RefreshSection(
            "Reminder history",
            () => ReplaceStrings(
                ReminderHistoryEntries,
                snapshot.ReminderHistory.Select(history => $"{history.FiredAtUtc.LocalDateTime:g} - {history.Message}")));

        RefreshSection(
            "Topic watcher results",
            () => ReplaceStrings(
                TopicWatcherResultEntries,
                snapshot.TopicWatcherResults
                    .OrderByDescending(result => result.DiscoveredAtUtc)
                    .Select(result => $"{result.DiscoveredAtUtc.LocalDateTime:g} - {result.Title}")));

        StatusMessage = $"Loaded {snapshot.Widgets.Count} widgets, {snapshot.LaunchActions.Count} actions, {snapshot.Reminders.Count} reminders, and {snapshot.TopicWatchers.Count} watchers.";
    }

    private void RefreshSection(string sectionName, Action refreshAction)
    {
        try
        {
            refreshAction();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Refresh {sectionName} section", ex);
            StatusMessage = $"Failed to refresh {sectionName}: {ex.Message}";
        }
    }

    private async Task ApplyThemeAsync()
    {
        if (SelectedThemeOption is null)
        {
            StatusMessage = "Select a theme first.";
            return;
        }

        try
        {
            await _overlayThemeService.SetThemeAsync(SelectedThemeOption.Theme, CancellationToken.None);
            StatusMessage = $"Theme set to {SelectedThemeOption.DisplayName}.";
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Apply theme '{SelectedThemeOption.DisplayName}'", ex);
            StatusMessage = $"Failed to apply theme: {ex.Message}";
        }
    }

    /// <summary>
    /// Persists a new widget immediately through the overlay command dispatcher so the
    /// overlay picks it up right away. Previously this method only inserted a draft
    /// editor into the local collection and relied on the user clicking Save, which
    /// confused everyone — "add" reads as a terminal action in every other desktop app.
    /// </summary>
    private async Task AddWidgetAsync(
        OverlayWidgetKind kind,
        string displayName,
        WidgetPayload? payload = null,
        int pollIntervalSeconds = 30)
    {
        var configuration = WidgetConfiguration.CreateDefault(
            id: Guid.NewGuid().ToString("N"),
            kind: kind,
            displayName: displayName,
            sortOrder: Widgets.Count,
            payload: payload,
            pollIntervalSeconds: pollIntervalSeconds);

        try
        {
            await _overlayCommandDispatcher.UpsertWidgetAsync(configuration, CancellationToken.None);
            await LoadAsync();
            StatusMessage = $"Added {KindLabel(kind)} widget.";
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Add {kind} widget", ex);
            StatusMessage = $"Failed to add widget: {ex.Message}";
        }
    }

    private static string KindLabel(OverlayWidgetKind kind) => kind switch
    {
        OverlayWidgetKind.Clock => "clock",
        OverlayWidgetKind.CpuUsage => "CPU",
        OverlayWidgetKind.MemoryUsage => "memory",
        OverlayWidgetKind.SystemHealth => "system",
        OverlayWidgetKind.InternetHealth => "internet",
        OverlayWidgetKind.FxRate => "FX rate",
        OverlayWidgetKind.GoldRate => "gold",
        OverlayWidgetKind.StockPrice => "stock",
        OverlayWidgetKind.CryptoPrice => "crypto",
        OverlayWidgetKind.LaunchAction => "action",
        OverlayWidgetKind.AiChat => "AI chat",
        _ => kind.ToString(),
    };

    private async Task MoveWidgetUpAsync(WidgetConfigurationEditorViewModel editor)
    {
        var currentIndex = Widgets.IndexOf(editor);
        if (currentIndex <= 0)
        {
            return;
        }

        try
        {
            await _overlayCommandDispatcher.MoveWidgetAsync(editor.Id, currentIndex - 1, CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Move widget '{editor.DisplayName}' up", ex);
            StatusMessage = $"Failed to move widget: {ex.Message}";
        }
    }

    private async Task MoveWidgetDownAsync(WidgetConfigurationEditorViewModel editor)
    {
        var currentIndex = Widgets.IndexOf(editor);
        if (currentIndex < 0 || currentIndex >= Widgets.Count - 1)
        {
            return;
        }

        try
        {
            await _overlayCommandDispatcher.MoveWidgetAsync(editor.Id, currentIndex + 1, CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Move widget '{editor.DisplayName}' down", ex);
            StatusMessage = $"Failed to move widget: {ex.Message}";
        }
    }

    private void UpdateWidgetReorderState()
    {
        var lastIndex = Widgets.Count - 1;
        for (var index = 0; index < Widgets.Count; index++)
        {
            var editor = Widgets[index];
            editor.CanMoveUp = index > 0;
            editor.CanMoveDown = index < lastIndex;
        }
    }

    private void AddLaunchAction()
    {
        LaunchActions.Insert(
            0,
            new LaunchActionEditorViewModel(
                new LaunchAction(
                    Id: Guid.NewGuid().ToString("N"),
                    Label: "New Action",
                    ActionType: LaunchActionType.Url,
                    Target: "https://example.com",
                    Arguments: null,
                    Enabled: true,
                    IconPath: null),
                SaveLaunchActionAsync,
                DeleteLaunchActionAsync,
                RunLaunchActionAsync));

        StatusMessage = "New launch action draft added. Save to persist it.";
    }

    private void AddReminder()
    {
        Reminders.Insert(
            0,
            new ReminderEditorViewModel(
                new Reminder(
                    Id: Guid.NewGuid().ToString("N"),
                    Title: "Reminder",
                    Message: "Do the thing.",
                    DueAtUtc: DateTimeOffset.UtcNow.AddHours(1),
                    Recurrence: ReminderRecurrence.OneTime,
                    Enabled: true,
                    LastFiredAtUtc: null),
                SaveReminderAsync,
                DeleteReminderAsync));

        StatusMessage = "New reminder draft added. Save to persist it.";
    }

    private void AddTopicWatcher()
    {
        TopicWatchers.Insert(
            0,
            new TopicWatcherEditorViewModel(
                new TopicWatcher(
                    Id: Guid.NewGuid().ToString("N"),
                    Name: "New Watcher",
                    Query: ".NET",
                    ProviderType: TopicWatcherProviderType.HackerNews,
                    Enabled: true,
                    FrequencyHours: 12,
                    LastRunUtc: null,
                    LastSuccessUtc: null),
                SaveTopicWatcherAsync,
                DeleteTopicWatcherAsync));

        StatusMessage = "New topic watcher draft added. Save to persist it.";
    }

    private void AddHotkeyBinding()
    {
        HotkeyBindings.Insert(
            0,
            new HotkeyBindingEditorViewModel(
                new HotkeyBinding(
                    Id: Guid.NewGuid().ToString("N"),
                    CommandKind: HotkeyCommandKind.ToggleOverlay,
                    Gesture: "Ctrl+Alt+Shift+O",
                    ActionId: null,
                    Enabled: true),
                SaveHotkeyBindingAsync,
                DeleteHotkeyBindingAsync));

        StatusMessage = "New hotkey draft added. Save to persist it.";
    }

    private async Task SaveWidgetAsync(WidgetConfigurationEditorViewModel editor)
    {
        try
        {
            // Widget edits go through the dispatcher (not the store directly) so the
            // overlay coordinator's in-memory configuration list stays in sync.
            var sortOrder = Widgets.IndexOf(editor);
            await _overlayCommandDispatcher.UpsertWidgetAsync(editor.ToModel(sortOrder), CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Save widget '{editor.DisplayName}'", ex);
            StatusMessage = $"Failed to save widget: {ex.Message}";
        }
    }

    private async Task DeleteWidgetAsync(WidgetConfigurationEditorViewModel editor)
    {
        try
        {
            await _overlayCommandDispatcher.RemoveWidgetAsync(editor.Id, CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Delete widget '{editor.DisplayName}'", ex);
            StatusMessage = $"Failed to delete widget: {ex.Message}";
        }
    }

    private async Task SaveLaunchActionAsync(LaunchActionEditorViewModel editor)
    {
        try
        {
            await _settingsStore.UpsertLaunchActionAsync(editor.ToModel(), CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Save launch action '{editor.Label}'", ex);
            StatusMessage = $"Failed to save action: {ex.Message}";
        }
    }

    private async Task DeleteLaunchActionAsync(LaunchActionEditorViewModel editor)
    {
        try
        {
            await _settingsStore.DeleteLaunchActionAsync(editor.Id, CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Delete launch action '{editor.Label}'", ex);
            StatusMessage = $"Failed to delete action: {ex.Message}";
        }
    }

    private async Task RunLaunchActionAsync(LaunchActionEditorViewModel editor)
    {
        try
        {
            var result = await _programLauncher.LaunchAsync(editor.ToModel(), CancellationToken.None);
            StatusMessage = result.Success
                ? $"Launched '{editor.Label}'."
                : $"Launch failed: {result.Message}";
            if (!result.Success)
            {
                _errorReporter.Report(
                    ErrorSource,
                    $"Run launch action '{editor.Label}'",
                    exception: null,
                    severity: ErrorSeverity.Warning,
                    message: result.Message);
            }
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Run launch action '{editor.Label}'", ex);
            StatusMessage = $"Launch failed: {ex.Message}";
        }
    }

    private async Task SaveReminderAsync(ReminderEditorViewModel editor)
    {
        try
        {
            await _settingsStore.UpsertReminderAsync(editor.ToModel(), CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Save reminder '{editor.Title}'", ex);
            StatusMessage = $"Failed to save reminder: {ex.Message}";
        }
    }

    private async Task DeleteReminderAsync(ReminderEditorViewModel editor)
    {
        try
        {
            await _settingsStore.DeleteReminderAsync(editor.Id, CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Delete reminder '{editor.Title}'", ex);
            StatusMessage = $"Failed to delete reminder: {ex.Message}";
        }
    }

    private async Task SaveTopicWatcherAsync(TopicWatcherEditorViewModel editor)
    {
        try
        {
            await _settingsStore.UpsertTopicWatcherAsync(editor.ToModel(), CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Save topic watcher '{editor.Name}'", ex);
            StatusMessage = $"Failed to save topic watcher: {ex.Message}";
        }
    }

    private async Task DeleteTopicWatcherAsync(TopicWatcherEditorViewModel editor)
    {
        try
        {
            await _settingsStore.DeleteTopicWatcherAsync(editor.Id, CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Delete topic watcher '{editor.Name}'", ex);
            StatusMessage = $"Failed to delete topic watcher: {ex.Message}";
        }
    }

    private async Task SaveHotkeyBindingAsync(HotkeyBindingEditorViewModel editor)
    {
        try
        {
            await _settingsStore.UpsertHotkeyBindingAsync(editor.ToModel(), CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Save hotkey binding '{editor.Gesture}'", ex);
            StatusMessage = $"Failed to save hotkey: {ex.Message}";
        }
    }

    private async Task DeleteHotkeyBindingAsync(HotkeyBindingEditorViewModel editor)
    {
        try
        {
            await _settingsStore.DeleteHotkeyBindingAsync(editor.Id, CancellationToken.None);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Delete hotkey binding '{editor.Gesture}'", ex);
            StatusMessage = $"Failed to delete hotkey: {ex.Message}";
        }
    }

    /// <summary>
    /// Reconciles <paramref name="collection"/> against <paramref name="desired"/> using a
    /// key-based diff. Existing editor view models whose key is still in the desired list are
    /// preserved (not replaced), so their transient UI state — unsaved edits, focus, command
    /// binding identity — survives the refresh. Items whose key disappears are removed with
    /// an individual <see cref="ObservableCollection{T}.RemoveAt"/> walking backward. New keys
    /// are inserted at their target position. Existing items that need to shift use
    /// <see cref="ObservableCollection{T}.Move"/> so the <c>ItemsControl</c> only reparents
    /// the containers that actually moved, rather than tearing down the whole panel.
    ///
    /// This replaces the old <c>Clear + foreach Add</c> pattern, which fired a single
    /// catastrophic <see cref="System.Collections.Specialized.NotifyCollectionChangedAction.Reset"/>
    /// event that cascaded through the entire visual tree and left the underlying
    /// <c>ItemsControl</c> container generator desynced from the backing collection.
    /// </summary>
    private static void ReconcileById<TEditor, TSource>(
        ObservableCollection<TEditor> collection,
        IReadOnlyList<TSource> desired,
        Func<TEditor, string> editorKey,
        Func<TSource, string> sourceKey,
        Func<TSource, TEditor> create)
        where TEditor : class
    {
        var existingByKey = new Dictionary<string, TEditor>(collection.Count);
        foreach (var editor in collection)
        {
            existingByKey[editorKey(editor)] = editor;
        }

        var orderedEditors = new List<TEditor>(desired.Count);
        var desiredKeys = new HashSet<string>(desired.Count);
        foreach (var source in desired)
        {
            var key = sourceKey(source);
            desiredKeys.Add(key);
            orderedEditors.Add(existingByKey.TryGetValue(key, out var editor) ? editor : create(source));
        }

        // Step 1: remove any editors whose keys are no longer in the desired set. Walk backward
        // so indices stay valid as items are removed.
        for (var index = collection.Count - 1; index >= 0; index--)
        {
            if (!desiredKeys.Contains(editorKey(collection[index])))
            {
                collection.RemoveAt(index);
            }
        }

        // Step 2: walk the desired list forward. For each position, either the collection
        // already has the correct editor there (skip), the editor exists later in the
        // collection (move it up), or the editor is new and needs to be inserted.
        for (var index = 0; index < orderedEditors.Count; index++)
        {
            var target = orderedEditors[index];

            if (index >= collection.Count)
            {
                collection.Add(target);
                continue;
            }

            if (ReferenceEquals(collection[index], target))
            {
                continue;
            }

            var existingIndex = collection.IndexOf(target);
            if (existingIndex >= 0)
            {
                collection.Move(existingIndex, index);
            }
            else
            {
                collection.Insert(index, target);
            }
        }
    }

    private static void ReplaceStrings(ObservableCollection<string> collection, IEnumerable<string> items)
    {
        var desired = items as IReadOnlyList<string> ?? items.ToList();

        for (var index = collection.Count - 1; index >= desired.Count; index--)
        {
            collection.RemoveAt(index);
        }

        for (var index = 0; index < desired.Count; index++)
        {
            if (index >= collection.Count)
            {
                collection.Add(desired[index]);
            }
            else if (!string.Equals(collection[index], desired[index], StringComparison.Ordinal))
            {
                collection[index] = desired[index];
            }
        }
    }
}
