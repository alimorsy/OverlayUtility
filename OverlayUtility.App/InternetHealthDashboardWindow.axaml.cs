using Avalonia.Controls;
using Avalonia.Interactivity;
using OverlayUtility.App.Styling.Glass;
using OverlayUtility.App.ViewModels;

namespace OverlayUtility.App;

public partial class InternetHealthDashboardWindow : Window
{
    public InternetHealthDashboardWindow()
    {
        InitializeComponent();
        Opened += OnOpened;
    }

    public InternetHealthDashboardWindow(InternetHealthDashboardViewModel viewModel)
        : this()
    {
        DataContext = viewModel;
    }

    public void ShowFor(string probeKey, string widgetTitle)
    {
        if (DataContext is InternetHealthDashboardViewModel viewModel)
        {
            viewModel.ShowFor(probeKey, widgetTitle);
        }
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        GlassWindowMotion.Materialize(this);
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
