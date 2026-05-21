using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Platform;
using Avalonia.Threading;
using OverlayUtility.App.Styling;
using OverlayUtility.App.Styling.Glass;

namespace OverlayUtility.App;

public sealed class NotificationWindow : Window
{
    public NotificationWindow(string title, string message)
    {
        Width = 360;
        Height = 124;
        CanResize = false;
        SystemDecorations = SystemDecorations.None;
        ShowInTaskbar = false;
        Topmost = true;
        Background = Brushes.Transparent;
        FontFamily = new FontFamily("Inter");
        ExtendClientAreaChromeHints = ExtendClientAreaChromeHints.NoChrome;
        ExtendClientAreaToDecorationsHint = true;
        TransparencyLevelHint = [WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.Blur, WindowTransparencyLevel.Transparent];

        Content = BuildContent(title, message);

        Opened += OnOpened;
    }

    /// <summary>
    /// Builds the same six-layer Liquid Glass composition that the XAML
    /// surfaces use, but in code because the notification needs to be created
    /// from non-XAML callsites and stay self-contained.
    /// </summary>
    private Control BuildContent(string title, string message)
    {
        var corner = GetResource(OverlayThemeResourceKeys.NotificationCornerRadius, new CornerRadius(20));

        var grid = new Grid
        {
            ClipToBounds = true,
        };

        grid.Children.Add(new SafeAcrylicBorder
        {
            Material = GetResource<ExperimentalAcrylicMaterial>(
                OverlayThemeResourceKeys.NotificationMaterial,
                new ExperimentalAcrylicMaterial
                {
                    BackgroundSource = AcrylicBackgroundSource.Digger,
                    TintColor = Color.Parse("#0E1422"),
                    TintOpacity = 0.42,
                    MaterialOpacity = 0.70,
                    FallbackColor = Color.Parse("#E60E1422"),
                    PlatformTransparencyCompensationLevel = 0.85,
                }),
            CornerRadius = corner,
            IsHitTestVisible = false,
        });

        grid.Children.Add(new Border
        {
            Background = GetResource<IBrush>(OverlayThemeResourceKeys.NotificationThicknessBrush, new SolidColorBrush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF))),
            CornerRadius = corner,
            IsHitTestVisible = false,
        });

        grid.Children.Add(new Border
        {
            Background = GetResource<IBrush>(OverlayThemeResourceKeys.NotificationLensingBrush, new SolidColorBrush(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF))),
            CornerRadius = corner,
            IsHitTestVisible = false,
        });

        grid.Children.Add(new Border
        {
            BorderBrush = GetResource<IBrush>(OverlayThemeResourceKeys.NotificationInnerRimBrush, new SolidColorBrush(Color.FromArgb(0x32, 0xFF, 0xFF, 0xFF))),
            BorderThickness = new Thickness(1),
            CornerRadius = corner,
            Margin = new Thickness(1),
            IsHitTestVisible = false,
        });

        grid.Children.Add(new Border
        {
            BorderBrush = GetResource<IBrush>(OverlayThemeResourceKeys.NotificationOuterRimBrush, new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF))),
            BorderThickness = new Thickness(1),
            CornerRadius = corner,
            IsHitTestVisible = false,
        });

        // Vertical accent strip on the left edge — visual anchor that gives
        // the toast a clear "this is from us" identity without needing an icon.
        var accentStrip = new Border
        {
            Width = 4,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = GetResource<IBrush>(OverlayThemeResourceKeys.NotificationAccentStripBrush, Brushes.SkyBlue),
            CornerRadius = new CornerRadius(corner.TopLeft, 0, 0, corner.BottomLeft),
            IsHitTestVisible = false,
        };
        grid.Children.Add(accentStrip);

        var content = new StackPanel
        {
            Margin = new Thickness(22, 16, 18, 16),
            Spacing = 6,
            Children =
            {
                new TextBlock
                {
                    Text = title,
                    FontFamily = new FontFamily("Inter"),
                    FontSize = 15,
                    FontWeight = FontWeight.Bold,
                    LetterSpacing = -0.2,
                    Foreground = GetResource<IBrush>(
                        OverlayThemeResourceKeys.NotificationTitleBrush,
                        Brushes.White),
                },
                new TextBlock
                {
                    Text = message,
                    FontFamily = new FontFamily("Inter"),
                    FontSize = 12,
                    FontWeight = FontWeight.Medium,
                    LineHeight = 16,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = GetResource<IBrush>(
                        OverlayThemeResourceKeys.NotificationMessageBrush,
                        new SolidColorBrush(Color.FromArgb(0xE6, 0xC9, 0xD6, 0xE8))),
                },
            },
        };
        grid.Children.Add(content);

        var shellRoot = new Border
        {
            BoxShadow = GetResource(
                OverlayThemeResourceKeys.NotificationShadow,
                BoxShadows.Parse("0 4 10 0 #4A000814, 0 22 48 0 #44000000")),
            CornerRadius = corner,
            Child = new Border
            {
                CornerRadius = corner,
                ClipToBounds = true,
                Child = grid,
            },
            // Materialize: start invisible and slightly small, animate in once
            // the window is on screen.
            Opacity = 0,
            RenderTransformOrigin = RelativePoint.Center,
            RenderTransform = TransformOperations.Parse("scale(0.96)"),
            Transitions = new Avalonia.Animation.Transitions
            {
                new Avalonia.Animation.DoubleTransition
                {
                    Property = OpacityProperty,
                    Duration = System.TimeSpan.FromMilliseconds(260),
                    Easing = new Avalonia.Animation.Easings.QuadraticEaseOut(),
                },
                new Avalonia.Animation.TransformOperationsTransition
                {
                    Property = RenderTransformProperty,
                    Duration = System.TimeSpan.FromMilliseconds(280),
                    Easing = new Avalonia.Animation.Easings.QuadraticEaseOut(),
                },
            },
        };

        return shellRoot;
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen is not null)
        {
            var x = screen.WorkingArea.X + screen.WorkingArea.Width - (int)Width - 24;
            var y = screen.WorkingArea.Y + 96;
            Position = new PixelPoint(x, y);
        }

        if (Content is Border shell)
        {
            Dispatcher.UIThread.Post(() =>
            {
                shell.Opacity = 1;
                shell.RenderTransform = TransformOperations.Parse("scale(1)");
            }, DispatcherPriority.Render);
        }

        DispatcherTimer.RunOnce(Close, TimeSpan.FromSeconds(4));
    }

    private static TResource GetResource<TResource>(string key, TResource fallback)
    {
        if (Application.Current?.Resources.TryGetResource(key, Application.Current.ActualThemeVariant, out var value) == true
            && value is TResource typedValue)
        {
            return typedValue;
        }

        return fallback;
    }
}
