using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OverlayUtility.App.Services;
using OverlayUtility.App.Styling.Aperture;
using OverlayUtility.App.Styling.Glass;
using OverlayUtility.App.ViewModels;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System;
using System.ComponentModel;
using System.Diagnostics;

namespace OverlayUtility.App;

public partial class MainWindow : Window
{
    private static readonly TimeSpan FloatingPositionCommitDelay = TimeSpan.FromMilliseconds(140);
    private static readonly TimeSpan PeekThroughUpdateInterval = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan ShellAnimInterval = TimeSpan.FromMilliseconds(16);
    private static readonly double ShellAnimDurationTicks =
        GlassWindowMotion.WindowResizeDurationMs * (double)Stopwatch.Frequency / 1000.0;

    private readonly DispatcherTimer _floatingPositionCommitTimer;
    private readonly DispatcherTimer _peekThroughTimer;
    private readonly DispatcherTimer _shellAnimTimer;
    private readonly DispatcherTimer _animationEnableTimer;
    private readonly IOverlayPeekThroughService? _overlayPeekThroughService;
    private ContentControl? _shellRoot;
    private bool _hasCompletedInitialLayout;
    private bool _isApplyingWindowLayout;
    private OverlayPoint? _pendingFloatingPosition;

    // Shell margin animation state. The window snaps to its final size
    // instantly; the ShellRoot left margin animates from a compensating
    // value to zero so the glass surface appears to grow/shrink smoothly
    // while the right edge stays perfectly anchored.
    private double _shellMarginFrom;
    private double _shellMarginTo;
    private double _shellAnimFinalWidth;
    private PixelPoint _shellAnimFinalPosition;
    private long _shellAnimStartTicks;

    public MainWindow()
    {
        InitializeComponent();
        _floatingPositionCommitTimer = new DispatcherTimer
        {
            Interval = FloatingPositionCommitDelay,
        };
        _floatingPositionCommitTimer.Tick += OnFloatingPositionCommitTimerTick;
        _peekThroughTimer = new DispatcherTimer
        {
            Interval = PeekThroughUpdateInterval,
        };
        _peekThroughTimer.Tick += OnPeekThroughTimerTick;
        _shellAnimTimer = new DispatcherTimer
        {
            Interval = ShellAnimInterval,
        };
        _shellAnimTimer.Tick += OnShellAnimTick;
        _animationEnableTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(GlassWindowMotion.MaterializeDurationMs + 50),
        };
        _animationEnableTimer.Tick += OnAnimationEnableTick;
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        IOverlayPeekThroughService overlayPeekThroughService,
        IOverlayThemeService overlayThemeService)
        : this()
    {
        _overlayPeekThroughService = overlayPeekThroughService;
        DataContext = viewModel;
        Width = viewModel.WindowWidth;
        Opened += OnOpened;
        Closed += OnClosed;
        PositionChanged += OnPositionChanged;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        ApertureCursorParallax.AttachToShell(this, overlayThemeService);
        // Match the Aperture shell corner radius (Lg = 16) so the Win32 region
        // and the visual rounded clip agree. With them mismatched (was 28),
        // the OS clip-mask was 12px larger than the visual radius, producing
        // a faint jagged ring around the corners where the acrylic compositor
        // anti-aliased one radius and the OS clipped at another.
        GlassWindowShaping.AttachRoundedRegion(this, ApertureTokens.Radius.Lg);
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        ApplyWindowLayout(viewModel);
        _hasCompletedInitialLayout = true;
        UpdatePeekThroughState();
        if (_overlayPeekThroughService?.IsSupported == true)
        {
            _peekThroughTimer.Start();
        }

        GlassWindowMotion.Materialize(this);
        _animationEnableTimer.Start();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        CommitPendingFloatingPosition();
        _floatingPositionCommitTimer.Stop();
        _peekThroughTimer.Stop();
        _shellAnimTimer.Stop();
        _animationEnableTimer.Stop();
        ResetPeekThroughState();

        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not nameof(MainWindowViewModel.WindowState)
            && e.PropertyName is not nameof(MainWindowViewModel.WindowWidth))
        {
            return;
        }

        if (sender is MainWindowViewModel viewModel)
        {
            ApplyWindowLayout(viewModel);
        }
    }

    private void OnPositionChanged(object? sender, PixelPointEventArgs e)
    {
        if (_isApplyingWindowLayout || DataContext is not MainWindowViewModel viewModel || viewModel.IsAnchored)
        {
            return;
        }

        _pendingFloatingPosition = ToOverlayPoint(e.Point);
        ScheduleFloatingPositionCommit();
        UpdatePeekThroughState();
    }

    private void OnAnchorButtonClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        var currentPosition = ToOverlayPoint(Position);

        if (viewModel.IsAnchored)
        {
            viewModel.UnanchorAt(currentPosition);
            _pendingFloatingPosition = currentPosition;
            ScheduleFloatingPositionCommit();
            return;
        }

        viewModel.AnchorTo(CreateAnchoredPlacement(), currentPosition);
        ClearPendingFloatingPosition();
    }

    private async void OnCompactButtonClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        try
        {
            await viewModel.ToggleCompactModeAsync();
        }
        catch (Exception)
        {
            // VM already reports internally; this catch prevents async void from
            // crashing the app if something escapes the VM's own handler.
        }
    }

    private void OnSettingsButtonClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        viewModel.OpenSettings();
    }

    private void OnExitButtonClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        viewModel.ExitApplication();
    }

    private void OnResetPositionButtonClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        ClearPendingFloatingPosition();
        viewModel.ResetWindowPosition();
    }

    private async void OnRefreshButtonClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        try
        {
            await viewModel.RefreshNowAsync();
        }
        catch (Exception)
        {
            // VM already reports internally; this catch prevents async void from
            // crashing the app if something escapes the VM's own handler.
        }
    }

    private void OnDragHandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel || viewModel.IsAnchored)
        {
            return;
        }

        if (e.Source is Visual visual && (visual as Button ?? visual.FindAncestorOfType<Button>()) is not null)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        BeginMoveDrag(e);
        e.Handled = true;
    }

    // ----------------------------------------------------------------
    //  Window layout
    // ----------------------------------------------------------------

    private void ApplyWindowLayout(MainWindowViewModel viewModel)
    {
        var targetWidth = viewModel.WindowWidth;
        var targetPosition = ResolvePosition(viewModel.WindowState, targetWidth);

        if (Math.Abs(Width - targetWidth) < 0.1 && Position == targetPosition)
        {
            return;
        }

        if (!_hasCompletedInitialLayout
            || !viewModel.IsLayoutAnimationEnabled
            || Math.Abs(Width - targetWidth) < 2.0)
        {
            ApplyWindowLayoutImmediate(viewModel, targetWidth, targetPosition);
            return;
        }

        AnimateShellResize(Width, targetWidth, targetPosition, viewModel);
    }

    private void ApplyWindowLayoutImmediate(
        MainWindowViewModel viewModel, double targetWidth, PixelPoint targetPosition)
    {
        _shellAnimTimer.Stop();

        // Clear any leftover animation margin.
        if (_shellRoot is not null)
        {
            _shellRoot.Margin = new Thickness(0);
        }

        _isApplyingWindowLayout = true;
        try
        {
            Width = targetWidth;
            Position = targetPosition;
        }
        finally
        {
            _isApplyingWindowLayout = false;
        }

        if (viewModel.IsAnchored)
        {
            ClearPendingFloatingPosition();
            return;
        }

        _pendingFloatingPosition = ToOverlayPoint(targetPosition);
        ScheduleFloatingPositionCommit();
        UpdatePeekThroughState();
    }

    // ----------------------------------------------------------------
    //  Shell margin animation
    //
    //  Instead of animating Window.Width + Position (which jitters because
    //  Avalonia issues separate native MoveWindow / SetWindowPos calls),
    //  we snap the window to its final size instantly and animate
    //  ShellRoot.Margin.Left from a compensating offset to zero. The
    //  window background is transparent, so only the glass shell is
    //  visible — the margin area is see-through.
    //
    //  Growing (add widget): Window snaps to target (wider). Margin
    //    starts at (delta, 0, 0, 0) and animates to 0. The shell
    //    appears to grow leftward; right edge stays anchored.
    //
    //  Shrinking (remove widget): Window stays at start (wider) width.
    //    Margin starts at 0 and animates to (delta, 0, 0, 0). The shell
    //    appears to shrink leftward; right edge stays anchored. When
    //    animation completes, the window snaps to target (narrower).
    // ----------------------------------------------------------------

    private void AnimateShellResize(
        double startWidth, double targetWidth, PixelPoint targetPosition,
        MainWindowViewModel viewModel)
    {
        _shellRoot ??= this.FindControl<ContentControl>("ShellRoot");
        if (_shellRoot is null)
        {
            ApplyWindowLayoutImmediate(viewModel, targetWidth, targetPosition);
            return;
        }

        var growing = targetWidth > startWidth;
        var delta = Math.Abs(targetWidth - startWidth);

        _shellMarginFrom = growing ? delta : 0;
        _shellMarginTo = growing ? 0 : delta;
        _shellAnimFinalWidth = targetWidth;
        _shellAnimFinalPosition = targetPosition;
        _shellAnimStartTicks = Stopwatch.GetTimestamp();

        // Set the initial margin so the shell visually starts at the old width.
        _shellRoot.Margin = new Thickness(_shellMarginFrom, 0, 0, 0);

        if (growing)
        {
            // Snap window to target (wider) size and position.
            // The margin is already set above, so the very next layout
            // pass renders the shell at the old visual width. The native
            // Position move is immediate (DWM shifts stale content left
            // by delta for one frame), but because the subsequent
            // animation also grows leftward, the brief overshoot reads
            // as the start of the motion rather than a "snap back".
            _isApplyingWindowLayout = true;
            try
            {
                Width = targetWidth;
                Position = targetPosition;
            }
            finally
            {
                _isApplyingWindowLayout = false;
            }
        }
        // Shrinking: window stays at current (wider) size until animation ends.

        if (!_shellAnimTimer.IsEnabled)
        {
            _shellAnimTimer.Start();
        }

        if (viewModel.IsAnchored)
        {
            ClearPendingFloatingPosition();
            return;
        }

        _pendingFloatingPosition = ToOverlayPoint(targetPosition);
        ScheduleFloatingPositionCommit();
    }

    private void OnShellAnimTick(object? sender, EventArgs e)
    {
        if (_shellRoot is null)
        {
            _shellAnimTimer.Stop();
            return;
        }

        var elapsed = Stopwatch.GetTimestamp() - _shellAnimStartTicks;
        var t = Math.Min(1.0, elapsed / ShellAnimDurationTicks);
        var eased = 1.0 - (1.0 - t) * (1.0 - t); // QuadraticEaseOut

        var currentMargin = _shellMarginFrom + (_shellMarginTo - _shellMarginFrom) * eased;
        _shellRoot.Margin = new Thickness(Math.Max(0, currentMargin), 0, 0, 0);

        UpdatePeekThroughState();

        if (t >= 1.0)
        {
            _shellAnimTimer.Stop();
            FinalizeShellResize();
        }
    }

    private void FinalizeShellResize()
    {
        if (_shellRoot is not null)
        {
            _shellRoot.Margin = new Thickness(0);
        }

        // For shrinking, the window was kept at the old (wider) size
        // during animation. Now snap to the target size. The shell
        // already fills the target width (margin is 0, window about to
        // shrink to match), so the visual change is imperceptible.
        if (Math.Abs(Width - _shellAnimFinalWidth) > 0.5)
        {
            _isApplyingWindowLayout = true;
            try
            {
                Width = _shellAnimFinalWidth;
                Position = _shellAnimFinalPosition;
            }
            finally
            {
                _isApplyingWindowLayout = false;
            }
        }

        UpdatePeekThroughState();
    }

    private void OnAnimationEnableTick(object? sender, EventArgs e)
    {
        _animationEnableTimer.Stop();

        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.IsLayoutAnimationEnabled = true;
        }
    }

    // ----------------------------------------------------------------
    //  Position resolution
    // ----------------------------------------------------------------

    private PixelPoint ResolvePosition(OverlayWindowState windowState, double windowWidthDip)
    {
        if (!windowState.IsAnchored)
        {
            return ResolveFloatingPosition(windowState, windowWidthDip);
        }

        return ResolveAnchoredPosition(windowState, windowWidthDip);
    }

    private PixelPoint ResolveFloatingPosition(OverlayWindowState windowState, double targetWidthDip)
    {
        var fallbackPosition = _pendingFloatingPosition
            ?? windowState.FloatingPosition
            ?? ToOverlayPoint(Position);

        if (!_hasCompletedInitialLayout)
        {
            return new PixelPoint(fallbackPosition.X, fallbackPosition.Y);
        }

        var currentWidth = ToPixels(GetCurrentWindowWidthDip());
        var targetWidth = ToPixels(targetWidthDip);
        if (currentWidth <= 0 || currentWidth == targetWidth)
        {
            return new PixelPoint(fallbackPosition.X, fallbackPosition.Y);
        }

        var rightEdge = Position.X + currentWidth;
        return new PixelPoint(rightEdge - targetWidth, fallbackPosition.Y);
    }

    private PixelPoint ResolveAnchoredPosition(OverlayWindowState windowState, double windowWidthDip)
    {
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen is null)
        {
            return Position;
        }

        var width = (int)Math.Ceiling(windowWidthDip * DesktopScaling);
        var x = screen.WorkingArea.X + screen.WorkingArea.Width - width - windowState.RightMargin;
        var y = screen.WorkingArea.Y + windowState.TopMargin;

        return new PixelPoint(x, y);
    }

    private OverlayAnchoredPlacement CreateAnchoredPlacement()
    {
        var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
        if (screen is null)
        {
            return new OverlayAnchoredPlacement(
                RightMargin: 16,
                TopMargin: 56);
        }

        var width = (int)Math.Ceiling(GetCurrentWindowWidthDip() * DesktopScaling);
        var rightMargin = Math.Max(0, screen.WorkingArea.X + screen.WorkingArea.Width - Position.X - width);
        var topMargin = Math.Max(0, Position.Y - screen.WorkingArea.Y);

        return new OverlayAnchoredPlacement(
            rightMargin,
            topMargin);
    }

    private double GetCurrentWindowWidthDip()
    {
        return Bounds.Width > 0
            ? Bounds.Width
            : Width;
    }

    // ----------------------------------------------------------------
    //  Floating position commit
    // ----------------------------------------------------------------

    private void OnFloatingPositionCommitTimerTick(object? sender, EventArgs e)
    {
        _floatingPositionCommitTimer.Stop();
        CommitPendingFloatingPosition();
    }

    private void OnPeekThroughTimerTick(object? sender, EventArgs e)
    {
        UpdatePeekThroughState();
    }

    private void ScheduleFloatingPositionCommit()
    {
        _floatingPositionCommitTimer.Stop();
        _floatingPositionCommitTimer.Start();
    }

    private void CommitPendingFloatingPosition()
    {
        if (_pendingFloatingPosition is null
            || DataContext is not MainWindowViewModel viewModel
            || viewModel.IsAnchored)
        {
            return;
        }

        var position = _pendingFloatingPosition;
        _pendingFloatingPosition = null;
        viewModel.UpdateFloatingPosition(position);
    }

    private void ClearPendingFloatingPosition()
    {
        _pendingFloatingPosition = null;
        _floatingPositionCommitTimer.Stop();
    }

    // ----------------------------------------------------------------
    //  Peek-through
    // ----------------------------------------------------------------

    private void UpdatePeekThroughState()
    {
        if (_overlayPeekThroughService?.IsSupported != true)
        {
            return;
        }

        var platformHandle = TryGetPlatformHandle();
        if (platformHandle?.Handle is not IntPtr nativeHandle || nativeHandle == IntPtr.Zero)
        {
            return;
        }

        _overlayPeekThroughService.Update(
            new OverlayPeekTarget(
                NativeHandle: nativeHandle,
                Frame: CreateCurrentWindowFrame(),
                IsVisible: IsVisible));
    }

    private void ResetPeekThroughState()
    {
        if (_overlayPeekThroughService?.IsSupported != true)
        {
            return;
        }

        _overlayPeekThroughService.Reset();
    }

    private OverlayWindowFrame CreateCurrentWindowFrame()
    {
        var width = ToPixels(GetCurrentWindowWidthDip());
        var height = Bounds.Height > 0
            ? ToPixels(Bounds.Height)
            : (int)Math.Ceiling(Height * DesktopScaling);

        return new OverlayWindowFrame(
            Position.X,
            Position.Y,
            Math.Max(0, width),
            Math.Max(0, height));
    }

    private int ToPixels(double dip)
    {
        return (int)Math.Ceiling(dip * DesktopScaling);
    }

    private static OverlayPoint ToOverlayPoint(PixelPoint point)
    {
        return new OverlayPoint(point.X, point.Y);
    }
}
