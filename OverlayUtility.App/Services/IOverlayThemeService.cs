using Avalonia.Controls;
using OverlayUtility.App.Styling;
using OverlayUtility.Core.Models;

namespace OverlayUtility.App.Services;

public interface IOverlayThemeService
{
    OverlayTheme CurrentTheme { get; }

    OverlayThemeDefinition CurrentDefinition { get; }

    event Action<OverlayThemeDefinition>? ThemeChanged;

    Task InitializeAsync(CancellationToken cancellationToken);

    Task SetThemeAsync(OverlayTheme theme, CancellationToken cancellationToken);

    void ApplyWindowTheme(Window window, OverlayThemedWindowKind windowKind);
}
