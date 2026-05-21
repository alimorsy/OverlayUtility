namespace OverlayUtility.App.ViewModels;

public sealed class OverlayWidgetRowViewModel
{
    public OverlayWidgetRowViewModel(IReadOnlyList<OverlayWidgetComponentViewModel> components)
    {
        Components = components;
    }

    public IReadOnlyList<OverlayWidgetComponentViewModel> Components { get; }
}
