using Microsoft.Extensions.DependencyInjection;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Platform.Windows.Audio;
using OverlayUtility.Platform.Windows.Hotkeys;
using OverlayUtility.Platform.Windows.Metrics;
using OverlayUtility.Platform.Windows.Windowing;
using System.Runtime.Versioning;

namespace OverlayUtility.Platform.Windows.DependencyInjection;

public static class ServiceCollectionExtensions
{
    [SupportedOSPlatform("windows")]
    public static IServiceCollection AddWindowsPlatformServices(this IServiceCollection services)
    {
        services.AddSingleton<ISystemMetricsProvider, WindowsSystemMetricsProvider>();
        services.AddSingleton<IGlobalHotkeyService, WindowsGlobalHotkeyService>();
        services.AddSingleton<IOverlayPeekThroughService, WindowsOverlayPeekThroughService>();
        services.AddSingleton<IAudioOutputService, WindowsAudioOutputService>();

        return services;
    }
}
