using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.App.Styling;

namespace OverlayUtility.App.Services;

public sealed class AvaloniaOverlayWindowService : IOverlayWindowService
{
    private readonly IAppErrorReporter _errorReporter;
    private readonly IServiceProvider _serviceProvider;
    private readonly IOverlayThemeService _overlayThemeService;
    private readonly ISettingsStore _settingsStore;
    private readonly IOverlayWindowStateStore _overlayWindowStateStore;
    private AiChatWindow? _aiChatWindow;
    private InternetHealthDashboardWindow? _internetHealthDashboardWindow;
    private MainWindow? _overlayWindow;
    private SettingsWindow? _settingsWindow;
    private bool _isExiting;
    private bool _isInitialized;

    public AvaloniaOverlayWindowService(
        IServiceProvider serviceProvider,
        IOverlayThemeService overlayThemeService,
        ISettingsStore settingsStore,
        IOverlayWindowStateStore overlayWindowStateStore,
        IAppErrorReporter errorReporter)
    {
        _serviceProvider = serviceProvider;
        _overlayThemeService = overlayThemeService;
        _settingsStore = settingsStore;
        _overlayWindowStateStore = overlayWindowStateStore;
        _errorReporter = errorReporter;
    }

    public bool IsOverlayVisible => _overlayWindow?.IsVisible == true;

    public bool IsSettingsVisible => _settingsWindow?.IsVisible == true;

    public event Action<bool>? OverlayVisibilityChanged;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (_isInitialized)
        {
            return;
        }

        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            throw new InvalidOperationException("Classic desktop lifetime is required.");
        }

        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _overlayWindow = _serviceProvider.GetRequiredService<MainWindow>();
        _overlayThemeService.ApplyWindowTheme(_overlayWindow, OverlayThemedWindowKind.Overlay);
        _overlayWindow.Closing += OnOverlayWindowClosing;
        _overlayWindowStateStore.StateChanged += OnOverlayWindowStateChanged;

        var preferences = await _settingsStore.LoadPreferencesAsync(cancellationToken);
        _overlayWindowStateStore.SetState(preferences.WindowState);

        desktop.MainWindow = _overlayWindow;
        _isInitialized = true;

        if (preferences.IsVisible)
        {
            _overlayWindow.Show();
            OverlayVisibilityChanged?.Invoke(true);
        }
    }

    public void ShowOverlay()
    {
        ExecuteOnUiThread(
            () =>
            {
                EnsureOverlayWindowInitialized();

                if (_overlayWindow!.IsVisible)
                {
                    _overlayWindow.Activate();
                    return;
                }

                _overlayWindow.Show();
                _overlayWindow.Activate();
                OverlayVisibilityChanged?.Invoke(true);
                PersistPreferences();
            });
    }

    public void HideOverlay()
    {
        ExecuteOnUiThread(
            () =>
            {
                EnsureOverlayWindowInitialized();

                if (!_overlayWindow!.IsVisible)
                {
                    return;
                }

                _overlayWindow.Hide();
                OverlayVisibilityChanged?.Invoke(false);
                PersistPreferences();
            });
    }

    public void ToggleOverlayVisibility()
    {
        ExecuteOnUiThread(
            () =>
            {
                if (IsOverlayVisible)
                {
                    HideOverlayCore();
                    return;
                }

                ShowOverlayCore();
            });
    }

    public void ShowSettings()
    {
        ExecuteOnUiThread(
            () =>
            {
                EnsureOverlayWindowInitialized();

                var settingsWindow = EnsureSettingsWindow();

                if (settingsWindow.IsVisible)
                {
                    settingsWindow.Activate();
                    return;
                }

                settingsWindow.Show();
                settingsWindow.Activate();
            });
    }

    public void HideSettings()
    {
        ExecuteOnUiThread(CloseSettingsWindow);
    }

    public void ShowInternetHealthDashboard(string probeKey, string widgetTitle)
    {
        ExecuteOnUiThread(
            () =>
            {
                EnsureOverlayWindowInitialized();

                var dashboardWindow = EnsureInternetHealthDashboardWindow();
                dashboardWindow.ShowFor(probeKey, widgetTitle);

                if (dashboardWindow.IsVisible)
                {
                    dashboardWindow.Activate();
                    return;
                }

                dashboardWindow.Show();
                dashboardWindow.Activate();
            });
    }

    public void HideInternetHealthDashboard()
    {
        ExecuteOnUiThread(CloseInternetHealthDashboardWindow);
    }

    public void ShowAiChat()
    {
        ExecuteOnUiThread(
            () =>
            {
                EnsureOverlayWindowInitialized();

                var chatWindow = EnsureAiChatWindow();
                chatWindow.PrepareForShow();

                if (chatWindow.IsVisible)
                {
                    chatWindow.Activate();
                    return;
                }

                chatWindow.Show();
                chatWindow.Activate();
            });
    }

    public void HideAiChat()
    {
        ExecuteOnUiThread(CloseAiChatWindow);
    }

    public void ExitApplication(int exitCode = 0)
    {
        ExecuteOnUiThread(
            () =>
            {
                EnsureOverlayWindowInitialized();

                _isExiting = true;
                _overlayWindowStateStore.StateChanged -= OnOverlayWindowStateChanged;
                _overlayWindow!.Closing -= OnOverlayWindowClosing;
                CloseSettingsWindow();
                CloseInternetHealthDashboardWindow();
                CloseAiChatWindow();
                _overlayWindow.Close();

                if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                {
                    desktop.Shutdown(exitCode);
                }
            });
    }

    private void ShowOverlayCore()
    {
        EnsureOverlayWindowInitialized();

        if (_overlayWindow!.IsVisible)
        {
            _overlayWindow.Activate();
            return;
        }

        _overlayWindow.Show();
        _overlayWindow.Activate();
        OverlayVisibilityChanged?.Invoke(true);
        PersistPreferences();
    }

    private void HideOverlayCore()
    {
        EnsureOverlayWindowInitialized();

        if (!_overlayWindow!.IsVisible)
        {
            return;
        }

        _overlayWindow.Hide();
        OverlayVisibilityChanged?.Invoke(false);
        PersistPreferences();
    }

    private void OnOverlayWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_isExiting)
        {
            return;
        }

        e.Cancel = true;
        HideOverlay();
    }

    private void OnOverlayWindowStateChanged(object? sender, OverlayWindowState state)
    {
        PersistPreferences();
    }

    private void PersistPreferences()
    {
        // Capture IsOverlayVisible and the window state SYNCHRONOUSLY on the caller's
        // thread (which is always the UI thread). Reading _overlayWindow.IsVisible from
        // inside the Task.Run body would throw InvalidOperationException because
        // Avalonia's Visual.IsVisible getter enforces UI-thread affinity.
        var isVisible = IsOverlayVisible;
        var windowState = _overlayWindowStateStore.CurrentState;

        _ = Task.Run(
            async () =>
            {
                try
                {
                    var existing = await _settingsStore.LoadPreferencesAsync(CancellationToken.None);
                    var nextPreferences = existing with
                    {
                        IsVisible = isVisible,
                        WindowState = windowState,
                    };

                    await _settingsStore.SavePreferencesAsync(nextPreferences, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    _errorReporter.Report(
                        source: "OverlayWindowService",
                        operation: "Persist overlay preferences",
                        exception: ex,
                        severity: ErrorSeverity.Warning);
                }
            });
    }

    private static void ExecuteOnUiThread(Action action)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
            return;
        }

        Dispatcher.UIThread.InvokeAsync(action).GetAwaiter().GetResult();
    }

    private void EnsureOverlayWindowInitialized()
    {
        if (!_isInitialized || _overlayWindow is null)
        {
            throw new InvalidOperationException("Overlay window has not been initialized.");
        }
    }

    private SettingsWindow EnsureSettingsWindow()
    {
        if (_settingsWindow is not null)
        {
            return _settingsWindow;
        }

        _settingsWindow = _serviceProvider.GetRequiredService<SettingsWindow>();
        _overlayThemeService.ApplyWindowTheme(_settingsWindow, OverlayThemedWindowKind.Settings);
        _settingsWindow.Closed += OnSettingsWindowClosed;

        return _settingsWindow;
    }

    private InternetHealthDashboardWindow EnsureInternetHealthDashboardWindow()
    {
        if (_internetHealthDashboardWindow is not null)
        {
            return _internetHealthDashboardWindow;
        }

        _internetHealthDashboardWindow = _serviceProvider.GetRequiredService<InternetHealthDashboardWindow>();
        _overlayThemeService.ApplyWindowTheme(_internetHealthDashboardWindow, OverlayThemedWindowKind.Dashboard);
        _internetHealthDashboardWindow.Closed += OnInternetHealthDashboardWindowClosed;

        return _internetHealthDashboardWindow;
    }

    private AiChatWindow EnsureAiChatWindow()
    {
        if (_aiChatWindow is not null)
        {
            return _aiChatWindow;
        }

        _aiChatWindow = _serviceProvider.GetRequiredService<AiChatWindow>();
        _overlayThemeService.ApplyWindowTheme(_aiChatWindow, OverlayThemedWindowKind.Chat);
        _aiChatWindow.Closed += OnAiChatWindowClosed;

        return _aiChatWindow;
    }

    private void CloseSettingsWindow()
    {
        if (_settingsWindow is null)
        {
            return;
        }

        var settingsWindow = _settingsWindow;
        _settingsWindow = null;
        settingsWindow.Closed -= OnSettingsWindowClosed;

        if (settingsWindow.IsVisible)
        {
            settingsWindow.Close();
            return;
        }

        settingsWindow.Close();
    }

    private void CloseInternetHealthDashboardWindow()
    {
        if (_internetHealthDashboardWindow is null)
        {
            return;
        }

        var dashboardWindow = _internetHealthDashboardWindow;
        _internetHealthDashboardWindow = null;
        dashboardWindow.Closed -= OnInternetHealthDashboardWindowClosed;
        dashboardWindow.Close();
    }

    private void CloseAiChatWindow()
    {
        if (_aiChatWindow is null)
        {
            return;
        }

        var chatWindow = _aiChatWindow;
        _aiChatWindow = null;
        chatWindow.Closed -= OnAiChatWindowClosed;
        chatWindow.Close();
    }

    private void OnSettingsWindowClosed(object? sender, EventArgs e)
    {
        if (sender is not SettingsWindow settingsWindow)
        {
            return;
        }

        settingsWindow.Closed -= OnSettingsWindowClosed;
        if (ReferenceEquals(_settingsWindow, settingsWindow))
        {
            _settingsWindow = null;
        }
    }

    private void OnInternetHealthDashboardWindowClosed(object? sender, EventArgs e)
    {
        if (sender is not InternetHealthDashboardWindow dashboardWindow)
        {
            return;
        }

        dashboardWindow.Closed -= OnInternetHealthDashboardWindowClosed;
        if (ReferenceEquals(_internetHealthDashboardWindow, dashboardWindow))
        {
            _internetHealthDashboardWindow = null;
        }
    }

    private void OnAiChatWindowClosed(object? sender, EventArgs e)
    {
        if (sender is not AiChatWindow chatWindow)
        {
            return;
        }

        chatWindow.Closed -= OnAiChatWindowClosed;
        if (ReferenceEquals(_aiChatWindow, chatWindow))
        {
            _aiChatWindow = null;
        }
    }
}
