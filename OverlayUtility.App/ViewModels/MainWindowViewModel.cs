using Avalonia;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using OverlayUtility.App.Layout;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace OverlayUtility.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private const string PinnedIconPath = "M8,1 L10.2,3.2 L9.2,5.6 L12.8,8.1 L11.7,9.2 L8,6.6 L4.3,9.2 L3.2,8.1 L6.8,5.6 L5.8,3.2 Z";
    private const string UnpinnedIconPath = "M3,3 L13,13 M8,1 L10.2,3.2 L9.2,5.6 L12.8,8.1 L11.7,9.2 L8,6.6 L4.3,9.2 L3.2,8.1 L6.8,5.6 L5.8,3.2 Z";
    private const string CompactIconPath = "M1,1 H7 V6 H1 Z M9,1 H15 V6 H9 Z M1,9 H7 V14 H1 Z M9,9 H15 V14 H9 Z";
    private const string StandardIconPath = "M1,4 H5 V12 H1 Z M6,4 H10 V12 H6 Z M11,4 H15 V12 H11 Z";
    private const string CloseIconPath = "M3,3 L13,13 M13,3 L3,13";
    private const string ResetPositionIconPath = "M2,5 V2 H5 M2,2 L6,6 M14,11 V14 H11 M14,14 L10,10 M6,2 H14 V10 M2,6 V14 H10";
    private const string RefreshIconPath = "M12.8,5.2 A5,5 0 1 0 13.5,9.8 M12.8,5.2 V1.8 M12.8,5.2 H9.4";
    private const string SettingsIconPath = "M8,1.5 L9.1,1.9 L9.8,3.2 L11.2,3.5 L12.3,2.8 L13.7,4.2 L13,5.3 L13.4,6.7 L14.5,7.5 L14.5,9.5 L13.4,10.3 L13,11.7 L13.7,12.8 L12.3,14.2 L11.2,13.5 L9.8,13.8 L9.1,15.1 L8,15.5 L6.9,15.1 L6.2,13.8 L4.8,13.5 L3.7,14.2 L2.3,12.8 L3,11.7 L2.6,10.3 L1.5,9.5 L1.5,7.5 L2.6,6.7 L3,5.3 L2.3,4.2 L3.7,2.8 L4.8,3.5 L6.2,3.2 L6.9,1.9 Z M8,5.5 A2.5,2.5 0 1 0 8,10.5 A2.5,2.5 0 1 0 8,5.5 Z";

    private const string ErrorSource = "MainWindow";

    private readonly IAppErrorReporter _errorReporter;
    private readonly ILaunchActionService _launchActionService;
    private readonly IOverlayCommandDispatcher _overlayCommandDispatcher;
    private readonly IOverlayWindowService _overlayWindowService;
    private readonly IOverlayStateStore _overlayStateStore;
    private readonly IOverlayWindowStateStore _overlayWindowStateStore;
    private readonly OverlayWidgetCommands _widgetCommands;
    private readonly ObservableCollection<OverlayWidgetItemViewModel> _widgets = new();
    private readonly ObservableCollection<OverlayWidgetRowGroupViewModel> _rows = new();
    private readonly ReadOnlyObservableCollection<OverlayWidgetItemViewModel> _readOnlyWidgets;
    private readonly ReadOnlyObservableCollection<OverlayWidgetRowGroupViewModel> _readOnlyRows;
    private bool _isDisposed;
    private bool _isLayoutAnimationEnabled;
    private OverlayWindowState _windowState;
    private bool _isCompactMode;
    private double _windowWidth = OverlayLayoutMetrics.MinimumWindowWidth;

    public MainWindowViewModel(
        ILaunchActionService launchActionService,
        IOverlayCommandDispatcher overlayCommandDispatcher,
        IOverlayWindowService overlayWindowService,
        IOverlayStateStore overlayStateStore,
        IOverlayWindowStateStore overlayWindowStateStore,
        IAppErrorReporter errorReporter)
    {
        _launchActionService = launchActionService;
        _overlayCommandDispatcher = overlayCommandDispatcher;
        _overlayWindowService = overlayWindowService;
        _overlayStateStore = overlayStateStore;
        _overlayWindowStateStore = overlayWindowStateStore;
        _errorReporter = errorReporter;
        _windowState = overlayWindowStateStore.CurrentState;
        _readOnlyWidgets = new ReadOnlyObservableCollection<OverlayWidgetItemViewModel>(_widgets);
        _readOnlyRows = new ReadOnlyObservableCollection<OverlayWidgetRowGroupViewModel>(_rows);
        _widgetCommands = new OverlayWidgetCommands(
            Invoke: InvokeWidgetAsync,
            MovePrevious: MoveWidgetPreviousAsync,
            MoveNext: MoveWidgetNextAsync,
            Remove: RemoveWidgetAsync);

        ApplyOverlaySnapshot(overlayStateStore.CurrentSnapshot);

        _overlayStateStore.SnapshotChanged += OnOverlayStateChanged;
        _overlayWindowStateStore.StateChanged += OnWindowStateChanged;
    }

    public ReadOnlyObservableCollection<OverlayWidgetItemViewModel> Widgets => _readOnlyWidgets;

    public ReadOnlyObservableCollection<OverlayWidgetRowGroupViewModel> Rows => _readOnlyRows;

    public OverlayWindowState WindowState
    {
        get => _windowState;
        private set
        {
            if (SetProperty(ref _windowState, value))
            {
                OnPropertyChanged(nameof(IsAnchored));
                OnPropertyChanged(nameof(PinIconPathData));
                OnPropertyChanged(nameof(PinToolTip));
            }
        }
    }

    public bool IsAnchored => WindowState.IsAnchored;

    public bool IsCompactMode
    {
        get => _isCompactMode;
        private set
        {
            if (SetProperty(ref _isCompactMode, value))
            {
                OnPropertyChanged(nameof(IsStandardMode));
                OnPropertyChanged(nameof(CompactIconPathData));
                OnPropertyChanged(nameof(CompactToolTip));
                OnPropertyChanged(nameof(ShellPadding));
                OnPropertyChanged(nameof(ShellMinHeight));
                OnPropertyChanged(nameof(ControlPanelWidth));
            }
        }
    }

    public bool IsStandardMode => !IsCompactMode;

    /// <summary>
    /// Mode-aware shell padding. Compact mode trims vertical padding so
    /// the overall shell fits the Chrome toolbar+bookmarks band (~80px).
    /// Standard mode keeps generous padding for the larger tile content.
    /// Horizontal padding stays constant at 20px so the shell width
    /// calculations in <see cref="OverlayLayoutMetrics"/> hold in both modes.
    /// </summary>
    public Thickness ShellPadding => IsCompactMode
        ? new Thickness(20, 12)
        : new Thickness(20, 16);

    /// <summary>
    /// Mode-aware minimum window height. Locks the shell to the toolbar
    /// form factor in each mode rather than auto-sizing fully to content,
    /// so the overlay's vertical footprint stays predictable.
    /// </summary>
    public double ShellMinHeight => IsCompactMode ? 84 : 156;

    public string PinIconPathData => IsAnchored ? PinnedIconPath : UnpinnedIconPath;

    public string CompactIconPathData => IsCompactMode ? StandardIconPath : CompactIconPath;

    public string CloseIconPathData => CloseIconPath;

    public string ResetPositionIconPathData => ResetPositionIconPath;

    public string RefreshIconPathData => RefreshIconPath;

    public string SettingsIconPathData => SettingsIconPath;

    public string PinToolTip => IsAnchored ? "Unpin overlay" : "Pin overlay";

    public string CompactToolTip => IsCompactMode ? "Switch to standard mode" : "Switch to compact mode";

    public string CloseToolTip => "Exit overlay utility";

    public string ResetPositionToolTip => "Reset overlay position";

    public string RefreshToolTip => "Refresh overlay data now";

    public string SettingsToolTip => "Open settings";

    public double WindowWidth
    {
        get => _windowWidth;
        private set => SetProperty(ref _windowWidth, value);
    }

    public double ControlPanelWidth => IsCompactMode
        ? OverlayLayoutMetrics.ControlPanelWidthCompact
        : OverlayLayoutMetrics.ControlPanelWidthStandard;

    public bool IsLayoutAnimationEnabled
    {
        get => _isLayoutAnimationEnabled;
        set => SetProperty(ref _isLayoutAnimationEnabled, value);
    }

    public async Task AddClockWidgetAsync()
    {
        try
        {
            await _overlayCommandDispatcher.AddClockWidgetAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, "Add clock widget", ex);
        }
    }

    public async Task ToggleCompactModeAsync()
    {
        try
        {
            await _overlayCommandDispatcher.ToggleCompactModeAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, "Toggle compact mode", ex);
        }
    }

    public async Task RefreshNowAsync()
    {
        try
        {
            await _overlayCommandDispatcher.RefreshNowAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, "Refresh widgets now", ex);
        }
    }

    public void OpenSettings()
    {
        try
        {
            _overlayWindowService.ShowSettings();
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, "Open settings window", ex);
        }
    }

    public void ExitApplication(int exitCode = 0)
    {
        try
        {
            _overlayWindowService.ExitApplication(exitCode);
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, "Exit application", ex);
        }
    }

    public void ResetWindowPosition()
    {
        _overlayWindowStateStore.SetState(OverlayWindowState.Default());
    }

    public void AnchorTo(OverlayAnchoredPlacement placement, OverlayPoint currentPosition)
    {
        _overlayWindowStateStore.AnchorTo(placement, currentPosition);
    }

    public void UnanchorAt(OverlayPoint currentPosition)
    {
        _overlayWindowStateStore.UnanchorAt(currentPosition);
    }

    public void UpdateFloatingPosition(OverlayPoint currentPosition)
    {
        _overlayWindowStateStore.UpdateFloatingPosition(currentPosition);
    }

    private void OnOverlayStateChanged(object? sender, OverlayStateSnapshot snapshot)
    {
        Dispatcher.UIThread.Post(() => ApplyOverlaySnapshot(snapshot));
    }

    private void ApplyOverlaySnapshot(OverlayStateSnapshot snapshot)
    {
        IsCompactMode = snapshot.DisplayMode == OverlayWidgetDisplayMode.Compact;
        WindowWidth = OverlayLayoutMetrics.CalculateWindowWidth(snapshot.Widgets.Count, snapshot.DisplayMode);

        ReconcileWidgets(snapshot);
        UpdateWidgetPositionMetadata();
        RebuildRows(snapshot.DisplayMode);
    }

    private void ReconcileWidgets(OverlayStateSnapshot snapshot)
    {
        var existingById = _widgets.ToDictionary(widget => widget.Id, widget => widget);
        var orderedWidgets = new List<OverlayWidgetItemViewModel>(snapshot.Widgets.Count);

        foreach (var widget in snapshot.Widgets.OrderBy(widget => widget.Order))
        {
            if (!existingById.TryGetValue(widget.Id, out var widgetViewModel))
            {
                widgetViewModel = new OverlayWidgetItemViewModel(_widgetCommands);
            }

            widgetViewModel.Update(widget, snapshot.DisplayMode);
            orderedWidgets.Add(widgetViewModel);
        }

        for (var index = _widgets.Count - 1; index >= 0; index--)
        {
            if (orderedWidgets.All(widget => widget.Id != _widgets[index].Id))
            {
                _widgets.RemoveAt(index);
            }
        }

        for (var index = 0; index < orderedWidgets.Count; index++)
        {
            var widgetViewModel = orderedWidgets[index];
            if (index >= _widgets.Count)
            {
                _widgets.Add(widgetViewModel);
                continue;
            }

            if (ReferenceEquals(_widgets[index], widgetViewModel))
            {
                continue;
            }

            var existingIndex = _widgets.IndexOf(widgetViewModel);
            if (existingIndex >= 0)
            {
                _widgets.Move(existingIndex, index);
            }
            else
            {
                _widgets.Insert(index, widgetViewModel);
            }
        }

        while (_widgets.Count > orderedWidgets.Count)
        {
            _widgets.RemoveAt(_widgets.Count - 1);
        }
    }

    private void UpdateWidgetPositionMetadata()
    {
        var total = _widgets.Count;
        foreach (var widget in _widgets)
        {
            widget.SetTotalWidgetCount(total);
        }
    }

    private void RebuildRows(OverlayWidgetDisplayMode displayMode)
    {
        if (_isDisposed)
        {
            return;
        }

        var flat = _widgets.ToList();
        var partitioned = OverlayLayoutMetrics.PartitionIntoRows(flat, displayMode);

        while (_rows.Count > partitioned.Count)
        {
            _rows.RemoveAt(_rows.Count - 1);
        }

        for (var rowIndex = 0; rowIndex < partitioned.Count; rowIndex++)
        {
            OverlayWidgetRowGroupViewModel rowGroup;
            if (rowIndex < _rows.Count)
            {
                rowGroup = _rows[rowIndex];
            }
            else
            {
                rowGroup = new OverlayWidgetRowGroupViewModel();
                _rows.Add(rowGroup);
            }

            SynchronizeRowGroup(rowGroup, partitioned[rowIndex]);
        }
    }

    private static void SynchronizeRowGroup(
        OverlayWidgetRowGroupViewModel rowGroup,
        IReadOnlyList<OverlayWidgetItemViewModel> desired)
    {
        var collection = rowGroup.Widgets;

        for (var index = collection.Count - 1; index >= desired.Count; index--)
        {
            collection.RemoveAt(index);
        }

        for (var index = 0; index < desired.Count; index++)
        {
            var target = desired[index];

            if (index >= collection.Count)
            {
                collection.Add(target);
                continue;
            }

            if (ReferenceEquals(collection[index], target))
            {
                continue;
            }

            var existingIndex = collection.IndexOf(target);
            if (existingIndex >= 0)
            {
                collection.Move(existingIndex, index);
            }
            else
            {
                collection.Insert(index, target);
            }
        }
    }

    private void OnWindowStateChanged(object? sender, OverlayWindowState state)
    {
        Dispatcher.UIThread.Post(() => WindowState = state);
    }

    public void Dispose()
    {
        _isDisposed = true;
        _overlayStateStore.SnapshotChanged -= OnOverlayStateChanged;
        _overlayWindowStateStore.StateChanged -= OnWindowStateChanged;
    }

    private async Task InvokeWidgetAsync(OverlayWidgetItemViewModel widget)
    {
        if (!widget.CanInvoke)
        {
            return;
        }

        try
        {
            switch (widget.InteractionKind)
            {
                case OverlayWidgetInteractionKind.LaunchAction when !string.IsNullOrWhiteSpace(widget.CommandTarget):
                    await _launchActionService.ExecuteAsync(widget.CommandTarget, CancellationToken.None);
                    break;
                case OverlayWidgetInteractionKind.InternetDashboard:
                    _overlayWindowService.ShowInternetHealthDashboard(widget.Id, widget.WidgetTitle);
                    break;
                case OverlayWidgetInteractionKind.AiChat:
                    _overlayWindowService.ShowAiChat();
                    break;
            }
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Invoke widget '{widget.WidgetTitle}'", ex);
        }
    }

    private async Task MoveWidgetPreviousAsync(OverlayWidgetItemViewModel widget)
    {
        if (widget.Order <= 0)
        {
            return;
        }

        try
        {
            await _overlayCommandDispatcher.MoveWidgetAsync(widget.Id, widget.Order - 1, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Move widget '{widget.WidgetTitle}' earlier", ex);
        }
    }

    private async Task MoveWidgetNextAsync(OverlayWidgetItemViewModel widget)
    {
        if (widget.Order >= _widgets.Count - 1)
        {
            return;
        }

        try
        {
            await _overlayCommandDispatcher.MoveWidgetAsync(widget.Id, widget.Order + 1, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Move widget '{widget.WidgetTitle}' later", ex);
        }
    }

    private async Task RemoveWidgetAsync(OverlayWidgetItemViewModel widget)
    {
        try
        {
            await _overlayCommandDispatcher.RemoveWidgetAsync(widget.Id, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _errorReporter.Report(ErrorSource, $"Remove widget '{widget.WidgetTitle}'", ex);
        }
    }
}
