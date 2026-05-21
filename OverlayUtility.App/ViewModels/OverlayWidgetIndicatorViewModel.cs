using Avalonia.Media;

namespace OverlayUtility.App.ViewModels;

public sealed class OverlayWidgetIndicatorViewModel
{
    public OverlayWidgetIndicatorViewModel(
        IBrush background,
        IBrush border,
        IBrush foreground,
        string toolTip,
        bool isDot,
        string? iconPathData = null)
    {
        Background = background;
        Border = border;
        Foreground = foreground;
        ToolTip = toolTip;
        IsDot = isDot;
        IconPathData = iconPathData;
    }

    public IBrush Background { get; }

    public IBrush Border { get; }

    public IBrush Foreground { get; }

    public string ToolTip { get; }

    public bool IsDot { get; }

    public bool HasIcon => !string.IsNullOrWhiteSpace(IconPathData);

    public string? IconPathData { get; }
}
