using System.Runtime.Versioning;
using Microsoft.Extensions.DependencyInjection;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Platform.Linux.Metrics;

namespace OverlayUtility.Platform.Linux.DependencyInjection;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Register the Linux platform services. The metrics provider is the only Linux-specific
    /// implementation we ship today; global hotkeys, audio mute, peek-through, and tray
    /// behavior fall back to the capability-aware Unsupported stubs that Infrastructure
    /// installs via <c>TryAddSingleton</c>. Because Infrastructure uses TryAdd, this method
    /// can be called in either order relative to <c>AddOverlayInfrastructure</c> without
    /// silently downgrading the metrics provider to a fallback.
    /// </summary>
    [SupportedOSPlatform("linux")]
    public static IServiceCollection AddLinuxPlatformServices(this IServiceCollection services)
    {
        services.AddSingleton<ISystemMetricsProvider, LinuxSystemMetricsProvider>();

        return services;
    }
}
