namespace OverlayUtility.App.ViewModels;

public abstract class OverlayWidgetTextElementViewModel : OverlayWidgetComponentViewModel
{
    protected OverlayWidgetTextElementViewModel(string text)
    {
        Text = text;
    }

    public string Text { get; }
}
