using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using OverlayUtility.App.Styling;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.App.Services;

public sealed class OverlayThemeService : IOverlayThemeService
{
    private static readonly IReadOnlyList<WindowTransparencyLevel> TransparentFallback =
    [
        WindowTransparencyLevel.Transparent,
    ];
    private static readonly OverlayThemeDefinition StartupSafeDefaultDefinition = new(
        OverlayTheme.Default,
        ThemeVariant.Default,
        new Dictionary<string, object>(),
        new Dictionary<OverlayThemedWindowKind, IReadOnlyList<WindowTransparencyLevel>>());

    private readonly IAppErrorReporter _errorReporter;
    private readonly ISettingsStore _settingsStore;
    private OverlayThemeDefinition _currentDefinition = StartupSafeDefaultDefinition;

    public OverlayThemeService(
        ISettingsStore settingsStore,
        IAppErrorReporter errorReporter)
    {
        _settingsStore = settingsStore;
        _errorReporter = errorReporter;
    }

    public OverlayTheme CurrentTheme => _currentDefinition.Theme;

    public OverlayThemeDefinition CurrentDefinition => _currentDefinition;

    public event Action<OverlayThemeDefinition>? ThemeChanged;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        var preferences = await _settingsStore.LoadPreferencesAsync(cancellationToken);
        try
        {
            await ApplyThemeInternalAsync(preferences.Theme, persist: false, cancellationToken);
        }
        catch (Exception ex)
        {
            _errorReporter.Report(
                source: "OverlayThemeService",
                operation: $"Initialize overlay theme '{preferences.Theme}'",
                exception: ex,
                severity: ErrorSeverity.Warning,
                message: $"Failed to initialize theme {preferences.Theme}. Falling back to the default theme.");
            _currentDefinition = OverlayThemeCatalog.CreateDefinition(OverlayTheme.Default);
            ApplyApplicationResources(_currentDefinition);
        }
    }

    public Task SetThemeAsync(OverlayTheme theme, CancellationToken cancellationToken)
    {
        return ApplyThemeInternalAsync(theme, persist: true, cancellationToken);
    }

    public void ApplyWindowTheme(Window window, OverlayThemedWindowKind windowKind)
    {
        ArgumentNullException.ThrowIfNull(window);

        // Keep the host window fully compositor-driven so acrylic/blur can show through.
        window.Background = Brushes.Transparent;
        TryApplyWindowTransparency(window, windowKind);
    }

    private async Task ApplyThemeInternalAsync(
        OverlayTheme theme,
        bool persist,
        CancellationToken cancellationToken)
    {
        if (persist)
        {
            var preferences = await _settingsStore.LoadPreferencesAsync(cancellationToken);
            if (preferences.Theme != theme)
            {
                await _settingsStore.SavePreferencesAsync(preferences with { Theme = theme }, cancellationToken);
            }
        }

        _currentDefinition = OverlayThemeCatalog.CreateDefinition(theme);
        ApplyApplicationResources(_currentDefinition);
        ApplyThemeToOpenWindows();
        ThemeChanged?.Invoke(_currentDefinition);
    }

    private static void ApplyApplicationResources(OverlayThemeDefinition definition)
    {
        if (Application.Current is null)
        {
            return;
        }

        // Publish all of the new theme's resources BEFORE switching the requested theme
        // variant. Flipping RequestedThemeVariant propagates an inherited-theme-variant
        // changed event synchronously through the visual tree, which wakes every
        // DynamicResourceExpression binding on every control that's currently mounted.
        // If the new resources are not yet in Application.Current.Resources at that
        // moment, those DynamicResource lookups transiently resolve to null. Any control
        // that reacts to a null Material (e.g. ExperimentalAcrylicBorder) then crashes
        // inside its property-changed handler when it tries to dispose an event
        // subscription against a now-null object. The fix is to make sure the dictionary
        // is fully populated when the cascade fires, so every binding sees a valid value.
        foreach (var resource in definition.Resources)
        {
            Application.Current.Resources[resource.Key] = resource.Value;
        }

        Application.Current.RequestedThemeVariant = definition.RequestedThemeVariant;
    }

    private void ApplyThemeToOpenWindows()
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            return;
        }

        foreach (var window in desktop.Windows)
        {
            ApplyWindowTheme(window, ResolveWindowKind(window));
        }
    }

    private void TryApplyWindowTransparency(Window window, OverlayThemedWindowKind windowKind)
    {
        if (!_currentDefinition.WindowTransparencyLevelsByKind.TryGetValue(windowKind, out var transparencyLevels))
        {
            transparencyLevels = [];
        }

        try
        {
            window.TransparencyLevelHint = [.. transparencyLevels];
        }
        catch (PlatformNotSupportedException ex)
        {
            _errorReporter.Report(
                source: "OverlayThemeService",
                operation: "Apply window transparency hint",
                exception: ex,
                severity: ErrorSeverity.Information,
                message: "Theme-specific window transparency is not supported on this platform/session. Falling back to transparent window hints.");
            TryApplyTransparencyFallback(window);
        }
        catch (NotSupportedException ex)
        {
            _errorReporter.Report(
                source: "OverlayThemeService",
                operation: "Apply window transparency hint",
                exception: ex,
                severity: ErrorSeverity.Information,
                message: "Theme-specific window transparency is not supported by the active Avalonia backend. Falling back to transparent window hints.");
            TryApplyTransparencyFallback(window);
        }
    }

    private static OverlayThemedWindowKind ResolveWindowKind(Window window)
    {
        return window switch
        {
            MainWindow => OverlayThemedWindowKind.Overlay,
            SettingsWindow => OverlayThemedWindowKind.Settings,
            NotificationWindow => OverlayThemedWindowKind.Notification,
            InternetHealthDashboardWindow => OverlayThemedWindowKind.Dashboard,
            AiChatWindow => OverlayThemedWindowKind.Chat,
            _ => OverlayThemedWindowKind.Overlay,
        };
    }

    private void TryApplyTransparencyFallback(Window window)
    {
        try
        {
            window.TransparencyLevelHint = [.. TransparentFallback];
        }
        catch (Exception fallbackException) when (fallbackException is PlatformNotSupportedException or NotSupportedException)
        {
            _errorReporter.Report(
                source: "OverlayThemeService",
                operation: "Apply transparent window fallback",
                exception: fallbackException,
                severity: ErrorSeverity.Information,
                message: "Transparent window fallback hints are also unavailable. The window will continue with platform defaults.");
        }
    }
}
