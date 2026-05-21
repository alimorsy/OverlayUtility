using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OverlayUtility.App.DependencyInjection;
using OverlayUtility.App.Diagnostics;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Infrastructure.DependencyInjection;
using OverlayUtility.Platform.Linux.DependencyInjection;
using OverlayUtility.Platform.Windows.DependencyInjection;
using Serilog;
using Serilog.Events;

namespace OverlayUtility.App;

internal static class Program
{
    public static IServiceProvider Services { get; private set; } = null!;

    [STAThread]
    public static void Main(string[] args)
    {
        // Configure Serilog up front so bootstrap-time exceptions make it to disk even if
        // DI itself fails to build. The logger is reconfigured with full DI-resolved sinks
        // once the host is up; this first pass is a self-sufficient emergency logger.
        var logDirectory = ResolveLogDirectory();
        Directory.CreateDirectory(logDirectory);
        Log.Logger = BuildSerilogLogger(logDirectory);

        try
        {
            using var host = CreateHostBuilder(args).Build();

            Services = host.Services;
            host.StartAsync().GetAwaiter().GetResult();

            GlobalExceptionHandlers.Install(Services);

            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

            host.StopAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            // Bootstrap-time failure before the DI-backed reporter is available. Log to Serilog
            // and show a last-ditch dialog so the user sees *something* instead of a silent
            // crash, then exit.
            Log.Fatal(ex, "Fatal error during application bootstrap. Exiting.");
            BootstrapFailureDialog.Show(ex);
            Environment.ExitCode = 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont();

        if (string.Equals(
            Environment.GetEnvironmentVariable("OVERLAYUTILITY_ENABLE_TRACE_LOGGING"),
            "1",
            StringComparison.Ordinal))
        {
            builder = builder.LogToTrace();
        }

        return builder;
    }

    private static IHostBuilder CreateHostBuilder(string[] args)
    {
        return Host.CreateDefaultBuilder(args)
            .UseSerilog((context, _, configuration) =>
            {
                var directory = ResolveLogDirectory();
                Directory.CreateDirectory(directory);

                // ReadFrom.Configuration pulls MinimumLevel, Overrides, and any extra sinks
                // from appsettings.json / appsettings.{Environment}.json. Users and developers
                // can now tune log verbosity without a rebuild.
                configuration.ReadFrom.Configuration(context.Configuration);
                ConfigureSerilogSinks(configuration, directory);
            })
            .ConfigureServices(
                (_, services) =>
                {
                    services.AddOverlayInfrastructure();
                    services.AddOverlayApp();

                    if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                    {
                        services.AddWindowsPlatformServices();
                    }
                    else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                    {
                        services.AddLinuxPlatformServices();
                    }
                });
    }

    private static Serilog.ILogger BuildSerilogLogger(string logDirectory)
    {
        // Bootstrap logger: self-sufficient for pre-DI exceptions. Uses hardcoded levels
        // because IConfiguration isn't available yet. The DI-wired logger (via UseSerilog)
        // supersedes this once the host is built, pulling levels from appsettings.json.
        var configuration = new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System.Net.Http", LogEventLevel.Warning)
            .Enrich.FromLogContext();
        ConfigureSerilogSinks(configuration, logDirectory);
        return configuration.CreateLogger();
    }

    /// <summary>
    /// Shared sink configuration used by both the bootstrap logger and the DI-wired logger.
    /// MinimumLevel and Overrides are NOT set here — the bootstrap logger hardcodes them, and
    /// the DI-wired logger reads them from <c>appsettings.json</c> via
    /// <c>ReadFrom.Configuration</c>.
    /// </summary>
    private static void ConfigureSerilogSinks(LoggerConfiguration configuration, string logDirectory)
    {
        configuration
            .Enrich.FromLogContext()
            .WriteTo.Console(
                outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}",
                formatProvider: CultureInfo.InvariantCulture)
            .WriteTo.File(
                path: Path.Combine(logDirectory, "overlayutility-.txt"),
                rollingInterval: RollingInterval.Day,
                rollOnFileSizeLimit: true,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                retainedFileCountLimit: 30,
                shared: true,
                flushToDiskInterval: TimeSpan.FromSeconds(2),
                outputTemplate: "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}",
                formatProvider: CultureInfo.InvariantCulture);
    }

    private static string ResolveLogDirectory()
    {
        // The real IAppDataDirectoryProvider isn't available until DI is built, so mirror its
        // behavior here for the bootstrap logger. Both paths end up resolving to the same
        // %LOCALAPPDATA%\OverlayUtility\logs folder; the DI-wired path is the source of truth
        // for everything else. If the OS can't resolve LocalApplicationData, fall back to the
        // OS temp directory so the bootstrap logger still has a writable home — losing logs
        // to a silent relative-path fallback would be worse than this compromise.
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            localAppData = Path.GetTempPath();
        }

        return Path.Combine(localAppData, "OverlayUtility", "logs");
    }
}
