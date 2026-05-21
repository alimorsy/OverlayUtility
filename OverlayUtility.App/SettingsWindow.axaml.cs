using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using OverlayUtility.App.Styling.Aperture;
using OverlayUtility.App.Styling.Glass;
using OverlayUtility.App.ViewModels;

namespace OverlayUtility.App;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
    }

    public SettingsWindow(SettingsWindowViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
        Opened += OnOpened;
        // Clip the window to a rounded shape so DWM doesn't paint acrylic
        // outside the rounded ShellRoot. Without this, the area between the
        // window edge and the rounded ShellRoot would render as a visible
        // translucent rectangle. Same Aperture corner radius as the visual.
        GlassWindowShaping.AttachRoundedRegion(this, ApertureTokens.Radius.Lg);
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        GlassWindowMotion.Materialize(this);

        if (DataContext is SettingsWindowViewModel viewModel)
        {
            await viewModel.LoadAsync();
        }
    }

    /// <summary>
    /// Title bar drag handler. The Settings window has no native title bar
    /// (SystemDecorations=None), so the custom title strip at the top of
    /// ShellRoot doubles as the drag handle. Mirrors the MainWindow pattern.
    /// </summary>
    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
