using Avalonia.Media;

namespace OverlayUtility.App.ViewModels;

public sealed class OverlayWidgetBadgeElementViewModel : OverlayWidgetComponentViewModel
{
    public OverlayWidgetBadgeElementViewModel(string text, IBrush background, IBrush foreground)
    {
        Text = text;
        Background = background;
        Foreground = foreground;
    }

    public string Text { get; }

    public IBrush Background { get; }

    public IBrush Foreground { get; }
}
