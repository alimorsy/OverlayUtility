using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Infrastructure.Configuration;
using OverlayUtility.Infrastructure.Diagnostics;
using OverlayUtility.Infrastructure.Persistence;
using OverlayUtility.Infrastructure.Persistence.Migrations;
using OverlayUtility.Infrastructure.Services;
using OverlayUtility.Infrastructure.Widgets;

namespace OverlayUtility.Infrastructure.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddOverlayInfrastructure(this IServiceCollection services)
    {
        // One-time process-wide Dapper configuration. Idempotent so it's safe to call from
        // tests that build their own DI container.
        DapperBootstrap.Configure();

        services.AddSingleton<IAppErrorReporter, AppErrorReporter>();

        services.AddOptions<OverlayBackgroundOptions>()
            .BindConfiguration(OverlayBackgroundOptions.SectionName);
        services.AddOptions<OpenAiOptions>()
            .BindConfiguration(OpenAiOptions.SectionName);

        services.AddHttpClient<IInternetProbeService, InternetProbeService>();
        services.AddHttpClient<IMarketDataProvider, MarketDataProvider>();

        // OpenAI is registered as a *named* HttpClientFactory client rather than a typed
        // client, because the service itself is pulled in by singleton consumers (the
        // coordinator). Typed clients captured by a singleton defeat the factory's handler
        // rotation and DNS refresh. The service resolves a fresh HttpClient per request.
        //
        // Base URL is read at use-time from IOptionsMonitor<OpenAiOptions> inside the
        // service, NOT during DI composition. Previously the env var was read here which
        // could leak into container logs and prevented runtime reconfiguration.
        services.AddHttpClient(OpenAiAssistantService.HttpClientName);
        services.AddSingleton<IAiAssistantService, OpenAiAssistantService>();
        // Registered via factory form (not via the static TimeProvider.System instance) so a
        // test container can Replace this descriptor with a FakeTimeProvider without having to
        // also replace every concrete consumer. P4 plans to retire IClockSource in favor of
        // TimeProvider everywhere; this registration is the bridge that enables it.
        services.TryAddSingleton<TimeProvider>(_ => TimeProvider.System);
        services.AddSingleton<IAppDataDirectoryProvider, AppDataDirectoryProvider>();
        services.AddSingleton<SqliteConnectionFactory>();
        services.AddSingleton<SchemaMigrationRunner>();
        services.AddSingleton<IMigration, M001_InitialSchema>();
        services.AddSingleton<IMigration, M002_LegacyColumnAdds>();
        services.AddSingleton<IMigration, M003_IndexesAndReferentialCleanup>();
        services.AddSingleton<IMigration, M004_UnixMsTimestamps>();
        services.AddSingleton<IMigration, M005_DropDeadAndLegacyColumns>();
        services.AddSingleton<IDatabaseInitializer, DatabaseInitializer>();
        services.AddSingleton<IRunHistoryStore, SqliteRunHistoryStore>();
        services.AddSingleton<ISettingsStore, SqliteSettingsStore>();
        services.AddSingleton<IClockSource, SystemClockSource>();
        services.AddSingleton<IOverlayStateStore, OverlayStateStore>();
        services.AddSingleton<IOverlayWindowStateStore, OverlayWindowStateStore>();
        services.AddSingleton<IProgramLauncher, ProgramLauncher>();
        services.AddSingleton<ILaunchActionService, LaunchActionService>();
        // Fallback registrations for platform-optional capabilities. These are TryAdd so that
        // any Platform.* project can layer a real implementation on top via plain AddSingleton
        // regardless of the order DI composition happens in. The fallbacks are capability-aware
        // — each one reports IsSupported = false so callers can degrade gracefully.
        services.TryAddSingleton<INotificationService, LogNotificationService>();
        services.TryAddSingleton<ICalendarProvider, NullCalendarProvider>();
        services.TryAddSingleton<IAudioOutputService, UnsupportedAudioOutputService>();
        services.TryAddSingleton<IGlobalHotkeyService, UnsupportedGlobalHotkeyService>();
        services.TryAddSingleton<IOverlayPeekThroughService, UnsupportedOverlayPeekThroughService>();
        services.TryAddSingleton<ITrayService, UnsupportedTrayService>();
        services.AddSingleton<IReminderScheduler, ReminderScheduler>();
        services.AddSingleton<ITopicWatcherService, TopicWatcherService>();
        services.AddSingleton<IScheduledTaskScheduler, ScheduledTaskScheduler>();
        services.AddSingleton<IScheduledTaskHandler, ConfiguredPromptScheduledTaskHandler>();
        services.AddSingleton<IWidgetProvider, ClockWidgetProvider>();
        services.AddSingleton<IWidgetProvider, SystemMetricsWidgetProvider>();
        services.AddSingleton<IWidgetProvider, InternetHealthWidgetProvider>();
        services.AddSingleton<IWidgetProvider, MarketWidgetProvider>();
        services.AddSingleton<IWidgetProvider, LaunchActionWidgetProvider>();
        services.AddSingleton<IWidgetProvider, AiChatWidgetProvider>();
        services.AddSingleton<WidgetConfigurationRepository>();
        services.AddSingleton<WidgetRefreshOrchestrator>();
        services.AddSingleton<WidgetSnapshotComposer>();
        services.AddSingleton<OverlayControlCoordinator>();
        services.AddSingleton<IOverlayCommandDispatcher>(serviceProvider => serviceProvider.GetRequiredService<OverlayControlCoordinator>());
        services.AddHostedService<ApplicationBootstrapService>();
        services.AddHostedService<OverlayControlService>();
        services.AddHostedService<HotkeyRegistrationService>();
        services.AddHostedService<ReminderBackgroundService>();
        services.AddHostedService<TopicWatcherBackgroundService>();
        services.AddHostedService<ScheduledTaskBackgroundService>();

        return services;
    }
}
