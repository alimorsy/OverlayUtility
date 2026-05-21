using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OverlayUtility.Core.Hotkeys;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.Text.Json;

namespace OverlayUtility.Infrastructure.Services;

/// <summary>
/// Runs schema migrations on startup and seeds default content into the user-editable settings
/// store. The seeding here is intentionally inline for now; Phase C of the Layer 2 follow-up
/// moves it behind <c>ISeedDataProvider</c> implementations registered as DI singletons.
/// </summary>
public sealed class ApplicationBootstrapService : IHostedService
{
    private readonly IDatabaseInitializer _databaseInitializer;
    private readonly IAppDataDirectoryProvider _appDataDirectoryProvider;
    private readonly ILogger<ApplicationBootstrapService> _logger;
    private readonly ISettingsStore _settingsStore;

    public ApplicationBootstrapService(
        IDatabaseInitializer databaseInitializer,
        IAppDataDirectoryProvider appDataDirectoryProvider,
        ISettingsStore settingsStore,
        ILogger<ApplicationBootstrapService> logger)
    {
        _databaseInitializer = databaseInitializer;
        _appDataDirectoryProvider = appDataDirectoryProvider;
        _settingsStore = settingsStore;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _databaseInitializer.InitializeAsync(cancellationToken);
        await EnsureSeedDataAsync(cancellationToken);
        _logger.LogInformation("Application bootstrap completed.");
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    private async Task EnsureSeedDataAsync(CancellationToken cancellationToken)
    {
        if (!await _settingsStore.PreferencesExistAsync(cancellationToken))
        {
            _logger.LogInformation("Seeding default overlay preferences.");
            await _settingsStore.SavePreferencesAsync(OverlayPreferences.Default(), cancellationToken);
        }

        if ((await _settingsStore.GetWidgetsAsync(cancellationToken)).Count == 0)
        {
            _logger.LogInformation("Seeding default widget configurations.");
            var defaults = new[]
            {
                WidgetConfiguration.CreateDefault("clock-default", OverlayWidgetKind.Clock, "Clock", 0, pollIntervalSeconds: 1),
                WidgetConfiguration.CreateDefault("cpu-default", OverlayWidgetKind.CpuUsage, "CPU", 1, pollIntervalSeconds: 3),
                WidgetConfiguration.CreateDefault("memory-default", OverlayWidgetKind.MemoryUsage, "RAM", 2, pollIntervalSeconds: 3),
                WidgetConfiguration.CreateDefault(
                    "internet-default",
                    OverlayWidgetKind.InternetHealth,
                    "Internet",
                    3,
                    payload: new InternetWidgetPayload("https://www.cloudflare.com/cdn-cgi/trace"),
                    pollIntervalSeconds: 10),
                WidgetConfiguration.CreateDefault(
                    "usd-egp-default",
                    OverlayWidgetKind.FxRate,
                    "USD/EGP",
                    4,
                    payload: new MarketWidgetPayload("USD:EGP", "EGP", "frankfurter"),
                    pollIntervalSeconds: 60),
                WidgetConfiguration.CreateDefault(
                    "btc-usd-default",
                    OverlayWidgetKind.CryptoPrice,
                    "BTC/USD",
                    5,
                    payload: new MarketWidgetPayload("bitcoin:usd", "USD", "coingecko"),
                    pollIntervalSeconds: 60),
            };

            await _settingsStore.UpsertWidgetsAsync(defaults, cancellationToken);
        }

        if ((await _settingsStore.GetLaunchActionsAsync(cancellationToken)).Count == 0)
        {
            _logger.LogInformation("Seeding default launch action.");
            // Seed a single "Open Local AppData" action as a smoke-test default. If the OS
            // can't resolve LocalApplicationData (unusual Linux/container configuration) skip
            // the seed entirely — an empty target would silently produce a launch action that
            // always fails when the user clicks it.
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrWhiteSpace(localAppData))
            {
                await _settingsStore.UpsertLaunchActionAsync(
                    new LaunchAction(
                        Id: "open-localappdata-default",
                        Label: "Open Local AppData",
                        ActionType: LaunchActionType.FileOrFolder,
                        Target: localAppData,
                        Arguments: null,
                        Enabled: true,
                        IconPath: null),
                    cancellationToken);
            }
        }

        var existingHotkeyBindings = await _settingsStore.GetHotkeyBindingsAsync(cancellationToken);
        if (existingHotkeyBindings.Count == 0)
        {
            _logger.LogInformation("Seeding default hotkey bindings.");
            var defaults = new[]
            {
                new HotkeyBinding(
                    Id: "toggle-overlay-default",
                    CommandKind: HotkeyCommandKind.ToggleOverlay,
                    Gesture: "Ctrl+Alt+O",
                    ActionId: null,
                    Enabled: true),
                new HotkeyBinding(
                    Id: "toggle-overlay-hide-default",
                    CommandKind: HotkeyCommandKind.ToggleOverlay,
                    Gesture: "Ctrl+Start+H",
                    ActionId: null,
                    Enabled: true),
                new HotkeyBinding(
                    Id: "toggle-mute-default",
                    CommandKind: HotkeyCommandKind.ToggleMute,
                    Gesture: "Ctrl+Alt+M",
                    ActionId: null,
                    Enabled: false),
                new HotkeyBinding(
                    Id: "launch-action-default",
                    CommandKind: HotkeyCommandKind.LaunchAction,
                    Gesture: "Ctrl+Alt+L",
                    ActionId: "open-localappdata-default",
                    Enabled: false),
            };

            foreach (var binding in defaults)
            {
                await _settingsStore.UpsertHotkeyBindingAsync(binding, cancellationToken);
            }
        }
        else if (!existingHotkeyBindings.Any(binding => binding.Id == "toggle-overlay-hide-default")
            && !existingHotkeyBindings.Any(
                binding => HotkeyGestureNormalizer.Normalize(binding.Gesture) == HotkeyGestureNormalizer.Normalize("Ctrl+Start+H")))
        {
            await _settingsStore.UpsertHotkeyBindingAsync(
                new HotkeyBinding(
                    Id: "toggle-overlay-hide-default",
                    CommandKind: HotkeyCommandKind.ToggleOverlay,
                    Gesture: "Ctrl+Start+H",
                    ActionId: null,
                    Enabled: true),
                cancellationToken);
        }

        if ((await _settingsStore.GetRemindersAsync(cancellationToken)).Count == 0)
        {
            _logger.LogInformation("Seeding default reminder.");
            await _settingsStore.UpsertReminderAsync(
                new Reminder(
                    Id: "stretch-reminder-default",
                    Title: "Stretch",
                    Message: "Take a quick stretch break.",
                    DueAtUtc: DateTimeOffset.UtcNow.AddMinutes(15),
                    Recurrence: ReminderRecurrence.Daily,
                    Enabled: false,
                    LastFiredAtUtc: null),
                cancellationToken);
        }

        if ((await _settingsStore.GetTopicWatchersAsync(cancellationToken)).Count == 0)
        {
            _logger.LogInformation("Seeding default topic watcher.");
            await _settingsStore.UpsertTopicWatcherAsync(
                new TopicWatcher(
                    Id: "dotnet-hn-default",
                    Name: ".NET on Hacker News",
                    Query: ".NET",
                    ProviderType: TopicWatcherProviderType.HackerNews,
                    Enabled: false,
                    FrequencyHours: 12,
                    LastRunUtc: null,
                    LastSuccessUtc: null),
                cancellationToken);
        }

        await EnsureScheduledTaskSeedDataAsync(cancellationToken);
    }

    private async Task EnsureScheduledTaskSeedDataAsync(CancellationToken cancellationToken)
    {
        var configurationDirectory = _appDataDirectoryProvider.GetScheduledTaskConfigurationDirectory();
        var salesTaskConfigPath = Path.Combine(configurationDirectory, "egypt-sales-check.json");

        if (!File.Exists(salesTaskConfigPath))
        {
            var salesTaskConfiguration = new ConfiguredPromptTaskConfiguration(
                NotificationTitle: "Egypt Sales Watch",
                SystemPrompt: """
                    You are a practical shopping research assistant.
                    Use web search when helpful.
                    Focus on products that can realistically be bought in Egypt or shipped to Egypt.
                    Prefer current promotions, discounts, coupon codes, seasonal deals, or price drops.
                    Report prices in EGP when possible and clearly mention store/source links in plain text.
                    Keep the first line a concise summary sentence.
                    Then provide a markdown report with sections for each interesting deal.
                    """,
                UserPrompt: """
                    Check online for notable sales, discounts, or strong value deals in Egypt for the following interests:
                    - mechanical keyboards
                    - gaming mice
                    - NVMe SSDs
                    - monitors
                    - tablets

                    Prioritize Egyptian retailers or stores that clearly ship to Egypt.
                    Mention why each deal is interesting, the current price, the previous price if available, and whether the deal appears time-limited.
                    If you do not find meaningful deals in a category, say so briefly instead of inventing one.
                    """,
                EnableWebSearch: true,
                Model: null,
                ReasoningEffort: "high",
                Verbosity: "medium",
                OutputFileName: "egypt-sales-check.md");

            var json = JsonSerializer.Serialize(
                salesTaskConfiguration,
                new JsonSerializerOptions
                {
                    WriteIndented = true,
                });
            await File.WriteAllTextAsync(salesTaskConfigPath, json, cancellationToken);
        }

        var existingTasks = await _settingsStore.GetScheduledTasksAsync(cancellationToken);
        if (!existingTasks.Any(task => task.Id == "egypt-sales-check"))
        {
            await _settingsStore.UpsertScheduledTaskAsync(
                new ScheduledTaskDefinition(
                    Id: "egypt-sales-check",
                    Name: "Egypt Sales Check",
                    HandlerKind: ScheduledTaskHandlerKind.ConfiguredPromptAi,
                    ConfigurationPath: salesTaskConfigPath,
                    Enabled: false,
                    Schedule: ScheduledTaskSchedule.DailyAt(new TimeOnly(10, 0)),
                    LastStartedAtUtc: null,
                    LastCompletedAtUtc: null,
                    LastSucceededAtUtc: null),
                cancellationToken);
        }
    }
}
