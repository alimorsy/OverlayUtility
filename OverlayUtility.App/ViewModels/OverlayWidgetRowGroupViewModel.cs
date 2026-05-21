using System.Collections.ObjectModel;

namespace OverlayUtility.App.ViewModels;

/// <summary>
/// A single horizontal row of widgets in the overlay shell. Exists so the shell can wrap
/// a long widget list into multiple rows by binding an outer <c>ItemsControl</c> to a
/// collection of row groups, each rendered as its own horizontal panel. Keeping the row
/// as its own view model (rather than, say, a group of indexes the shell reads into a
/// panel) means the shell layout templates can stay declarative — no code-behind panel
/// rebuilds on every snapshot.
/// </summary>
public sealed class OverlayWidgetRowGroupViewModel
{
    public OverlayWidgetRowGroupViewModel()
    {
        Widgets = new ObservableCollection<OverlayWidgetItemViewModel>();
    }

    public ObservableCollection<OverlayWidgetItemViewModel> Widgets { get; }
}
