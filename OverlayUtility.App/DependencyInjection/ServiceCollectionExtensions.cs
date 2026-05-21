using Microsoft.Extensions.DependencyInjection;
using OverlayUtility.App.Services;
using OverlayUtility.App.ViewModels;
using OverlayUtility.Core.Interfaces;

namespace OverlayUtility.App.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddOverlayApp(this IServiceCollection services)
    {
        services.AddSingleton<IOverlayThemeService, OverlayThemeService>();
        services.AddSingleton<IOverlayWindowService, AvaloniaOverlayWindowService>();
        // ITrayService is NOT registered here — the tray menu lives in App.axaml as native
        // NativeMenu markup with code-behind handlers. Infrastructure's TryAddSingleton
        // fallback (UnsupportedTrayService) provides the ITrayService contract for any
        // consumer that queries IsSupported or calls Initialize().
        services.AddSingleton<INotificationService, AvaloniaNotificationService>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();
        // ErrorLogViewModel is a singleton because it owns the subscription to IAppErrorReporter
        // and the in-memory mirror of the error ring buffer. Transient would cause every new
        // Settings window to miss the historical entries that happened before it opened.
        services.AddSingleton<ErrorLogViewModel>();
        services.AddTransient<AiChatWindowViewModel>();
        services.AddTransient<AiChatWindow>();
        services.AddTransient<InternetHealthDashboardViewModel>();
        services.AddTransient<InternetHealthDashboardWindow>();
        services.AddTransient<SettingsWindowViewModel>();
        services.AddTransient<SettingsWindow>();

        return services;
    }
}
