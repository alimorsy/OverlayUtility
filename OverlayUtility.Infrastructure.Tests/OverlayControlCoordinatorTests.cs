using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Services;
using OverlayUtility.Infrastructure.Tests.Fakes;
using OverlayUtility.Infrastructure.Widgets;

namespace OverlayUtility.Infrastructure.Tests;

public class OverlayControlCoordinatorTests
{
    [Fact]
    public async Task InitializeAsync_Publishes_RepositoryBacked_Default_Widgets()
    {
        var store = new OverlayStateStore();
        var clockSource = new FakeClockSource("09:15:30");
        var settings = new InMemorySettingsStore().SeedWidgets(
            WidgetConfiguration.CreateDefault("clock-1", OverlayWidgetKind.Clock, "Clock", 0, pollIntervalSeconds: 1));
        var coordinator = CreateCoordinator(store, clockSource, settings: settings);

        await coordinator.InitializeAsync(CancellationToken.None);

        var snapshot = store.CurrentSnapshot;

        Assert.Single(snapshot.Widgets);
        Assert.Equal(
            clockSource.GetSnapshot().Timestamp.ToLocalTime().ToString("HH:mm:ss", CultureInfo.CurrentCulture),
            snapshot.Widgets[0].GetStandardPrimary());
        Assert.Equal(OverlayWidgetDisplayMode.Standard, snapshot.DisplayMode);
    }

    [Fact]
    public async Task AddClockWidget_Appends_A_New_Widget_Without_Restart()
    {
        var store = new OverlayStateStore();
        var coordinator = CreateCoordinator(store);

        await coordinator.InitializeAsync(CancellationToken.None);
        await coordinator.AddClockWidgetAsync(CancellationToken.None);

        var snapshot = store.CurrentSnapshot;

        Assert.Equal(2, snapshot.Widgets.Count);
        Assert.Collection(
            snapshot.Widgets,
            widget => Assert.Equal(0, widget.Order),
            widget => Assert.Equal(1, widget.Order));
    }

    [Fact]
    public async Task ToggleCompactMode_Updates_Snapshot_Mode_And_RemoveWidget_Deletes_Target_Widget()
    {
        var store = new OverlayStateStore();
        var coordinator = CreateCoordinator(store);

        await coordinator.InitializeAsync(CancellationToken.None);
        await coordinator.AddClockWidgetAsync(CancellationToken.None);

        var widgetId = store.CurrentSnapshot.Widgets[0].Id;

        await coordinator.ToggleCompactModeAsync(CancellationToken.None);
        await coordinator.RemoveWidgetAsync(widgetId, CancellationToken.None);

        var snapshot = store.CurrentSnapshot;

        Assert.Single(snapshot.Widgets);
        Assert.Equal(OverlayWidgetDisplayMode.Compact, snapshot.DisplayMode);
        Assert.DoesNotContain(snapshot.Widgets, widget => widget.Id == widgetId);
    }

    [Fact]
    public async Task MoveWidget_Reorders_Widget_Sequence_Without_Restart()
    {
        var store = new OverlayStateStore();
        var coordinator = CreateCoordinator(store);

        await coordinator.InitializeAsync(CancellationToken.None);
        await coordinator.AddClockWidgetAsync(CancellationToken.None);
        await coordinator.AddClockWidgetAsync(CancellationToken.None);

        var thirdWidgetId = store.CurrentSnapshot.Widgets[2].Id;

        await coordinator.MoveWidgetAsync(thirdWidgetId, 0, CancellationToken.None);

        var snapshot = store.CurrentSnapshot;

        Assert.Equal(thirdWidgetId, snapshot.Widgets[0].Id);
        Assert.Collection(
            snapshot.Widgets,
            widget => Assert.Equal(0, widget.Order),
            widget => Assert.Equal(1, widget.Order),
            widget => Assert.Equal(2, widget.Order));
    }

    [Fact]
    public async Task RefreshAsync_Populates_System_Internet_And_Market_Widgets()
    {
        var store = new OverlayStateStore();
        var settings = new InMemorySettingsStore().SeedWidgets(
            WidgetConfiguration.CreateDefault("cpu-1", OverlayWidgetKind.CpuUsage, "CPU", 0),
            WidgetConfiguration.CreateDefault("ram-1", OverlayWidgetKind.MemoryUsage, "RAM", 1),
            WidgetConfiguration.CreateDefault("net-1", OverlayWidgetKind.InternetHealth, "Internet", 2),
            WidgetConfiguration.CreateDefault("fx-1", OverlayWidgetKind.FxRate, "USD/EGP", 3, payload: new MarketWidgetPayload("USD:EGP", "EGP", null)));
        var coordinator = CreateCoordinator(store, settings: settings);

        await coordinator.InitializeAsync(CancellationToken.None);
        await coordinator.RefreshAsync(CancellationToken.None);

        var snapshot = store.CurrentSnapshot;

        Assert.Equal(4, snapshot.Widgets.Count);
        Assert.Equal("42%", snapshot.Widgets[0].GetStandardPrimary());
        Assert.Equal("64%", snapshot.Widgets[1].GetStandardPrimary());
        Assert.Equal("25 ms", snapshot.Widgets[2].GetStandardPrimary());
        Assert.Equal("49.75 EGP", snapshot.Widgets[3].GetStandardPrimary());
    }

    [Fact]
    public async Task RefreshAsync_Builds_Combined_System_Health_Widget()
    {
        var store = new OverlayStateStore();
        var settings = new InMemorySettingsStore().SeedWidgets(
            WidgetConfiguration.CreateDefault("sys-1", OverlayWidgetKind.SystemHealth, "System", 0));
        var coordinator = CreateCoordinator(store, settings: settings);

        await coordinator.InitializeAsync(CancellationToken.None);

        var widget = Assert.Single(store.CurrentSnapshot.Widgets);

        // SystemHealth now follows the three-tier widget design with two value
        // rows: a SYSTEM eyebrow, then CPU value + rail, then RAM value + rail.
        // That's 5 rows total — one eyebrow, two values, two progress rails.
        Assert.Equal(OverlayWidgetKind.SystemHealth, widget.Kind);
        Assert.Equal(5, widget.StandardLayout.Rows.Count);

        var eyebrow = Assert.IsType<OverlayWidgetTextComponent>(widget.StandardLayout.Rows[0].Components[0]);
        Assert.Equal(OverlayWidgetTextRole.Label, eyebrow.Role);
        Assert.Equal("SYSTEM", eyebrow.Text);

        var cpuValue = Assert.IsType<OverlayWidgetTextComponent>(widget.StandardLayout.Rows[1].Components[0]);
        Assert.Contains("42%", cpuValue.Text, System.StringComparison.Ordinal);

        Assert.IsType<OverlayWidgetProgressComponent>(widget.StandardLayout.Rows[2].Components[0]);

        var ramValue = Assert.IsType<OverlayWidgetTextComponent>(widget.StandardLayout.Rows[3].Components[0]);
        Assert.Contains("64%", ramValue.Text, System.StringComparison.Ordinal);

        Assert.IsType<OverlayWidgetProgressComponent>(widget.StandardLayout.Rows[4].Components[0]);
    }

    [Fact]
    public async Task RefreshAsync_Builds_Ai_Widget_From_Assistant_Status()
    {
        var store = new OverlayStateStore();
        var settings = new InMemorySettingsStore().SeedWidgets(
            WidgetConfiguration.CreateDefault("ai-1", OverlayWidgetKind.AiChat, "AI Assistant", 0));
        var coordinator = CreateCoordinator(
            store,
            settings: settings,
            aiAssistantService: new FakeAiAssistantService(
                new AiAssistantStatusSnapshot(
                    IsConfigured: false,
                    Model: "gpt-5.4",
                    PrimaryText: "API key needed",
                    SecondaryText: "Set OPENAI_API_KEY to use gpt-5.4.")));

        await coordinator.InitializeAsync(CancellationToken.None);

        var widget = Assert.Single(store.CurrentSnapshot.Widgets);
        Assert.Equal(OverlayWidgetKind.AiChat, widget.Kind);
        Assert.Equal(OverlayWidgetInteractionKind.AiChat, widget.Interaction?.Kind);
        Assert.Equal("API key needed", widget.GetStandardPrimary());
    }

    [Fact]
    public async Task RefreshAsync_Builds_Internet_Widget_Status_Indicator_For_Healthy_Latency()
    {
        var store = new OverlayStateStore();
        var settings = new InMemorySettingsStore().SeedWidgets(
            WidgetConfiguration.CreateDefault("net-1", OverlayWidgetKind.InternetHealth, "Internet", 0));
        var coordinator = CreateCoordinator(
            store,
            settings: settings,
            internetProbeService: new FakeInternetProbeService(CreateInternetSnapshot(latencyMilliseconds: 42)));

        await coordinator.InitializeAsync(CancellationToken.None);

        var internetWidget = Assert.Single(store.CurrentSnapshot.Widgets);
        Assert.NotNull(internetWidget.StandardLayout?.TopRightIndicator);
        var indicator = internetWidget.StandardLayout!.TopRightIndicator!;

        Assert.Equal(OverlayWidgetInteractionKind.InternetDashboard, internetWidget.Interaction?.Kind);
        Assert.Equal(OverlayWidgetIndicatorVisual.Dot, indicator.Visual);
        Assert.Equal(OverlayWidgetIndicatorTone.Success, indicator.Tone);
    }

    [Fact]
    public async Task RefreshAsync_Builds_Internet_Widget_Status_Indicator_For_Extended_Drops()
    {
        var store = new OverlayStateStore();
        var settings = new InMemorySettingsStore().SeedWidgets(
            WidgetConfiguration.CreateDefault("net-1", OverlayWidgetKind.InternetHealth, "Internet", 0));
        var coordinator = CreateCoordinator(
            store,
            settings: settings,
            internetProbeService: new FakeInternetProbeService(
                CreateInternetSnapshot(
                    isOnline: false,
                    latencyMilliseconds: null,
                    consecutiveFailureCount: 6)));

        await coordinator.InitializeAsync(CancellationToken.None);

        var internetWidget = Assert.Single(store.CurrentSnapshot.Widgets);
        Assert.NotNull(internetWidget.StandardLayout?.TopRightIndicator);
        var indicator = internetWidget.StandardLayout!.TopRightIndicator!;

        Assert.Equal(OverlayWidgetIndicatorVisual.Disconnected, indicator.Visual);
        Assert.Equal(OverlayWidgetIndicatorTone.Danger, indicator.Tone);
    }

    [Fact]
    public async Task RefreshAsync_Respects_Widget_Poll_Intervals_For_Expensive_Sources()
    {
        var store = new OverlayStateStore();
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 4, 6, 12, 0, 0, TimeSpan.Zero));
        var metricsProvider = new CountingSystemMetricsProvider(new SystemMetricsSnapshot(DateTimeOffset.UtcNow, 42, 64));
        var internetProbeService = new CountingInternetProbeService(CreateInternetSnapshot());
        var marketDataProvider = new CountingMarketDataProvider();
        var settings = new InMemorySettingsStore().SeedWidgets(
            WidgetConfiguration.CreateDefault("cpu-1", OverlayWidgetKind.CpuUsage, "CPU", 0, pollIntervalSeconds: 3),
            WidgetConfiguration.CreateDefault("net-1", OverlayWidgetKind.InternetHealth, "Internet", 1, pollIntervalSeconds: 10),
            WidgetConfiguration.CreateDefault("fx-1", OverlayWidgetKind.FxRate, "USD/EGP", 2, payload: new MarketWidgetPayload("USD:EGP", "EGP", null), pollIntervalSeconds: 60));
        var coordinator = CreateCoordinator(
            store,
            settings: settings,
            timeProvider: timeProvider,
            systemMetricsProvider: metricsProvider,
            internetProbeService: internetProbeService,
            marketDataProvider: marketDataProvider);

        await coordinator.InitializeAsync(CancellationToken.None);
        await coordinator.RefreshAsync(CancellationToken.None);

        Assert.Equal(1, metricsProvider.CallCount);
        Assert.Equal(1, internetProbeService.CallCount);
        Assert.Equal(1, marketDataProvider.CallCount);

        timeProvider.Advance(TimeSpan.FromSeconds(3));
        await coordinator.RefreshAsync(CancellationToken.None);

        Assert.Equal(2, metricsProvider.CallCount);
        Assert.Equal(1, internetProbeService.CallCount);
        Assert.Equal(1, marketDataProvider.CallCount);
    }

    [Fact]
    public async Task RefreshNowAsync_Bypasses_Deferred_Poll_Schedule()
    {
        var store = new OverlayStateStore();
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 4, 6, 12, 0, 0, TimeSpan.Zero));
        var metricsProvider = new CountingSystemMetricsProvider(new SystemMetricsSnapshot(DateTimeOffset.UtcNow, 42, 64));
        var internetProbeService = new CountingInternetProbeService(CreateInternetSnapshot());
        var marketDataProvider = new CountingMarketDataProvider();
        var settings = new InMemorySettingsStore().SeedWidgets(
            WidgetConfiguration.CreateDefault("cpu-1", OverlayWidgetKind.CpuUsage, "CPU", 0, pollIntervalSeconds: 30),
            WidgetConfiguration.CreateDefault("net-1", OverlayWidgetKind.InternetHealth, "Internet", 1, pollIntervalSeconds: 30),
            WidgetConfiguration.CreateDefault("fx-1", OverlayWidgetKind.FxRate, "USD/EGP", 2, payload: new MarketWidgetPayload("USD:EGP", "EGP", null), pollIntervalSeconds: 60));
        var coordinator = CreateCoordinator(
            store,
            settings: settings,
            timeProvider: timeProvider,
            systemMetricsProvider: metricsProvider,
            internetProbeService: internetProbeService,
            marketDataProvider: marketDataProvider);

        await coordinator.InitializeAsync(CancellationToken.None);
        await coordinator.RefreshNowAsync(CancellationToken.None);

        Assert.Equal(2, metricsProvider.CallCount);
        Assert.Equal(2, internetProbeService.CallCount);
        Assert.Equal(2, marketDataProvider.CallCount);
    }

    private static OverlayControlCoordinator CreateCoordinator(
        OverlayStateStore store,
        FakeClockSource? clockSource = null,
        InMemorySettingsStore? settings = null,
        TimeProvider? timeProvider = null,
        IAiAssistantService? aiAssistantService = null,
        ISystemMetricsProvider? systemMetricsProvider = null,
        IInternetProbeService? internetProbeService = null,
        IMarketDataProvider? marketDataProvider = null)
    {
        settings ??= new InMemorySettingsStore().SeedWidgets(
            WidgetConfiguration.CreateDefault("clock-1", OverlayWidgetKind.Clock, "Clock", 0, pollIntervalSeconds: 1));

        // Make sure the launch action provider has *some* action so the existing
        // launch-action defaults can resolve when tests don't override it.
        if ((settings.GetLaunchActionsAsync(CancellationToken.None).Result).Count == 0)
        {
            settings.SeedLaunchActions(
                new LaunchAction(
                    Id: "open-localappdata-default",
                    Label: "Open Local AppData",
                    ActionType: LaunchActionType.FileOrFolder,
                    Target: "C:\\Temp",
                    Arguments: null,
                    Enabled: true,
                    IconPath: null));
        }

        var providers = new IWidgetProvider[]
        {
            new ClockWidgetProvider(clockSource ?? new FakeClockSource("10:00:00")),
            new SystemMetricsWidgetProvider(
                systemMetricsProvider ?? new FakeSystemMetricsProvider(new SystemMetricsSnapshot(DateTimeOffset.UtcNow, 42, 64)),
                NullAppErrorReporter.Instance),
            new InternetHealthWidgetProvider(
                internetProbeService ?? new FakeInternetProbeService(CreateInternetSnapshot())),
            new MarketWidgetProvider(marketDataProvider ?? new FakeMarketDataProvider(), NullLogger<MarketWidgetProvider>.Instance),
            new LaunchActionWidgetProvider(settings),
            new AiChatWidgetProvider(
                aiAssistantService ?? new FakeAiAssistantService(
                    new AiAssistantStatusSnapshot(
                        IsConfigured: true,
                        Model: "gpt-5.4",
                        PrimaryText: "Ask AI",
                        SecondaryText: "gpt-5.4 with optional web search"))),
        };

        var effectiveTimeProvider = timeProvider ?? TimeProvider.System;
        var repository = new WidgetConfigurationRepository(settings);
        var orchestrator = new WidgetRefreshOrchestrator(
            providers,
            effectiveTimeProvider,
            NullAppErrorReporter.Instance,
            NullLogger<WidgetRefreshOrchestrator>.Instance);
        var composer = new WidgetSnapshotComposer(providers);

        return new OverlayControlCoordinator(repository, orchestrator, composer, store);
    }

    private static InternetHealthSnapshot CreateInternetSnapshot(
        bool isOnline = true,
        double? latencyMilliseconds = 25,
        int consecutiveFailureCount = 0)
    {
        return new InternetHealthSnapshot(
            ProbeKey: "net-1",
            Target: "https://www.cloudflare.com/cdn-cgi/trace",
            CapturedAtUtc: DateTimeOffset.UtcNow,
            IsOnline: isOnline,
            CurrentLatencyMilliseconds: latencyMilliseconds,
            AverageLatencyMilliseconds: 30,
            LastSuccessfulProbeUtc: isOnline ? DateTimeOffset.UtcNow : DateTimeOffset.UtcNow.AddSeconds(-10),
            ConsecutiveFailureCount: consecutiveFailureCount,
            TotalProbeCount: 12,
            TotalDroppedProbeCount: consecutiveFailureCount,
            State: isOnline ? WidgetFetchState.Success : WidgetFetchState.Error,
            ErrorMessage: isOnline ? null : "Timed out");
    }

    private sealed class FakeClockSource : IClockSource
    {
        private readonly ClockSnapshot _clockSnapshot;

        public FakeClockSource(string displayText)
        {
            var parts = displayText.Split(':', StringSplitOptions.TrimEntries);
            var localNow = DateTimeOffset.Now;

            _clockSnapshot = new ClockSnapshot(
                new DateTimeOffset(
                    localNow.Year,
                    localNow.Month,
                    localNow.Day,
                    int.Parse(parts[0], CultureInfo.InvariantCulture),
                    int.Parse(parts[1], CultureInfo.InvariantCulture),
                    int.Parse(parts[2], CultureInfo.InvariantCulture),
                    localNow.Offset));
        }

        public ClockSnapshot GetSnapshot() => _clockSnapshot;
    }

    private sealed class FakeSystemMetricsProvider : ISystemMetricsProvider
    {
        private readonly SystemMetricsSnapshot _snapshot;
        public FakeSystemMetricsProvider(SystemMetricsSnapshot snapshot) => _snapshot = snapshot;
        public Task<SystemMetricsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
            => Task.FromResult(_snapshot);
    }

    private sealed class FakeInternetProbeService : IInternetProbeService
    {
        private readonly InternetHealthSnapshot _snapshot;
        public FakeInternetProbeService(InternetHealthSnapshot snapshot) => _snapshot = snapshot;
        public Task<InternetHealthSnapshot> ProbeAsync(string probeKey, string? target, CancellationToken cancellationToken)
            => Task.FromResult(_snapshot with { ProbeKey = probeKey, Target = target ?? _snapshot.Target });
        public InternetHealthStatisticsSnapshot GetStatisticsSnapshot(string probeKey, string? target = null)
            => InternetHealthStatisticsSnapshot.Empty(probeKey, target ?? _snapshot.Target);
        public void RemoveProbe(string probeKey) { }
    }

    private sealed class FakeMarketDataProvider : IMarketDataProvider
    {
        public Task<MarketQuote> GetQuoteAsync(MarketWidgetConfig configuration, CancellationToken cancellationToken)
        {
            var value = configuration.Kind switch
            {
                OverlayWidgetKind.FxRate => 49.75m,
                OverlayWidgetKind.GoldRate => 3350m,
                OverlayWidgetKind.StockPrice => 210.50m,
                OverlayWidgetKind.CryptoPrice => 68500m,
                _ => 0m,
            };

            return Task.FromResult(
                new MarketQuote(
                    WidgetId: configuration.WidgetId,
                    Symbol: configuration.Symbol,
                    QuoteCurrency: configuration.QuoteCurrency,
                    Value: value,
                    AsOfUtc: DateTimeOffset.UtcNow,
                    State: WidgetFetchState.Success,
                    ErrorMessage: null));
        }
    }

    private sealed class FakeAiAssistantService : IAiAssistantService
    {
        private readonly AiAssistantStatusSnapshot _status;
        public FakeAiAssistantService(AiAssistantStatusSnapshot status) => _status = status;
        public AiAssistantStatusSnapshot GetStatus() => _status;
        public Task<AiAssistantResponse> SendAsync(AiAssistantRequest request, CancellationToken cancellationToken)
            => Task.FromResult(new AiAssistantResponse(true, "Test response", _status.Model, DateTimeOffset.UtcNow));
    }

    private sealed class CountingSystemMetricsProvider : ISystemMetricsProvider
    {
        private readonly SystemMetricsSnapshot _snapshot;
        public CountingSystemMetricsProvider(SystemMetricsSnapshot snapshot) => _snapshot = snapshot;
        public int CallCount { get; private set; }
        public Task<SystemMetricsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(_snapshot);
        }
    }

    private sealed class CountingInternetProbeService : IInternetProbeService
    {
        private readonly InternetHealthSnapshot _snapshot;
        public CountingInternetProbeService(InternetHealthSnapshot snapshot) => _snapshot = snapshot;
        public int CallCount { get; private set; }
        public Task<InternetHealthSnapshot> ProbeAsync(string probeKey, string? target, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(_snapshot with { ProbeKey = probeKey, Target = target ?? _snapshot.Target });
        }
        public InternetHealthStatisticsSnapshot GetStatisticsSnapshot(string probeKey, string? target = null)
            => InternetHealthStatisticsSnapshot.Empty(probeKey, target ?? _snapshot.Target);
        public void RemoveProbe(string probeKey) { }
    }

    private sealed class CountingMarketDataProvider : IMarketDataProvider
    {
        public int CallCount { get; private set; }
        public Task<MarketQuote> GetQuoteAsync(MarketWidgetConfig configuration, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(
                new MarketQuote(
                    WidgetId: configuration.WidgetId,
                    Symbol: configuration.Symbol,
                    QuoteCurrency: configuration.QuoteCurrency,
                    Value: 49.75m,
                    AsOfUtc: DateTimeOffset.UtcNow,
                    State: WidgetFetchState.Success,
                    ErrorMessage: null));
        }
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;
        public FakeTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;
        public override DateTimeOffset GetUtcNow() => _utcNow;
        public void Advance(TimeSpan by) => _utcNow = _utcNow.Add(by);
    }
}
