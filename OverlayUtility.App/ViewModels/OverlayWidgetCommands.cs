namespace OverlayUtility.App.ViewModels;

/// <summary>
/// The set of callbacks every overlay widget item view model needs. Passed by the
/// containing view model (the main overlay) so each widget can raise its invoke,
/// reorder, and remove intents without knowing about the orchestration layer. Using
/// a single value object keeps the <see cref="OverlayWidgetItemViewModel"/> constructor
/// short and makes it trivial to add new commands (e.g. "duplicate", "pin") in one
/// place instead of expanding a four-argument list.
/// </summary>
public sealed record OverlayWidgetCommands(
    Func<OverlayWidgetItemViewModel, Task> Invoke,
    Func<OverlayWidgetItemViewModel, Task> MovePrevious,
    Func<OverlayWidgetItemViewModel, Task> MoveNext,
    Func<OverlayWidgetItemViewModel, Task> Remove);
