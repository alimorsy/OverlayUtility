using Avalonia.Controls;
using Avalonia.Interactivity;
using OverlayUtility.App.Styling.Glass;
using OverlayUtility.App.ViewModels;

namespace OverlayUtility.App;

public partial class AiChatWindow : Window
{
    public AiChatWindow()
    {
        InitializeComponent();
        Opened += OnOpened;
        Closed += OnClosed;
    }

    public AiChatWindow(AiChatWindowViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }

    public void PrepareForShow()
    {
        if (DataContext is AiChatWindowViewModel viewModel)
        {
            viewModel.PrepareForShow();
        }
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        GlassWindowMotion.Materialize(this);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        // The VM owns a CancellationTokenSource for in-flight AI requests (Phase 1 P1.10).
        // Dispose it on window close so a long-running request doesn't keep chewing bandwidth.
        (DataContext as IDisposable)?.Dispose();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
