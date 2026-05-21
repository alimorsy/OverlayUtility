using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using OverlayUtility.App.Diagnostics;
using OverlayUtility.App.Services;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using System;
using System.Threading;

namespace OverlayUtility.App;

public partial class App : Application
{
    // Resolved once during OnFrameworkInitializationCompleted so tray handlers don't need
    // to hit the service locator on every click. This is the only place App.axaml.cs reaches
    // into DI — the tray menu is defined in App.axaml as NativeMenu markup, and these
    // handlers are the code-behind for its Click events.
    private IOverlayWindowService? _overlayWindowService;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var errorReporter = Program.Services.GetRequiredService<IAppErrorReporter>();

            try
            {
                GlobalExceptionHandlers.InstallDispatcherHook(Program.Services);
            }
            catch (Exception ex)
            {
                errorReporter.Report("App", "Install UI dispatcher exception hook", ex, ErrorSeverity.Warning);
            }

            try
            {
                var themeService = Program.Services.GetRequiredService<IOverlayThemeService>();
                themeService.InitializeAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                errorReporter.Report(
                    source: "App",
                    operation: "Initialize overlay theme",
                    exception: ex,
                    severity: ErrorSeverity.Warning,
                    message: "Theme initialization failed. Continuing with built-in defaults.");
            }

            try
            {
                _overlayWindowService = Program.Services.GetRequiredService<IOverlayWindowService>();
                _overlayWindowService.InitializeAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                errorReporter.Report("App", "Initialize overlay window service", ex, ErrorSeverity.Critical);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void OnTrayShowOverlay(object? sender, EventArgs e)
    {
        _overlayWindowService?.ShowOverlay();
    }

    private void OnTrayHideOverlay(object? sender, EventArgs e)
    {
        _overlayWindowService?.HideOverlay();
    }

    private void OnTrayOpenSettings(object? sender, EventArgs e)
    {
        _overlayWindowService?.ShowSettings();
    }

    private void OnTrayExit(object? sender, EventArgs e)
    {
        _overlayWindowService?.ExitApplication();
    }
}
