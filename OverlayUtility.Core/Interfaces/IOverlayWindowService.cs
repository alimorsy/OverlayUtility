namespace OverlayUtility.Core.Interfaces;

public interface IOverlayWindowService
{
    bool IsOverlayVisible { get; }

    bool IsSettingsVisible { get; }

    event Action<bool>? OverlayVisibilityChanged;

    Task InitializeAsync(CancellationToken cancellationToken);

    void ShowOverlay();

    void HideOverlay();

    void ToggleOverlayVisibility();

    void ShowSettings();

    void HideSettings();

    void ShowInternetHealthDashboard(string probeKey, string widgetTitle);

    void HideInternetHealthDashboard();

    void ShowAiChat();

    void HideAiChat();

    void ExitApplication(int exitCode = 0);
}
