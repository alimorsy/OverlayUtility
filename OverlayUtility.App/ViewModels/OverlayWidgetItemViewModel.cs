using Avalonia;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OverlayUtility.App.Layout;
using OverlayUtility.App.Styling;
using OverlayUtility.App.Styling.Aperture;
using OverlayUtility.Core.Models;

namespace OverlayUtility.App.ViewModels;

public sealed partial class OverlayWidgetItemViewModel : ObservableObject
{
    private const string WarningIconPath = "M8,2 L14,14 H2 Z M8,5.2 L8,9.2 M8,11.2 L8,11.6";
    private const string DisconnectedIconPath = "M4,4 L12,12 M12,4 L4,12";

    // Fallback brushes used only if Application.Current.Resources hasn't been
    // populated yet (early startup). Real values come from the theme catalog.
    private static readonly ISolidColorBrush FallbackTransparent = new SolidColorBrush(Colors.Transparent);
    private static readonly ISolidColorBrush FallbackWhite = new SolidColorBrush(Colors.White);
    private static readonly ISolidColorBrush FallbackDark = new SolidColorBrush(Color.FromRgb(0x10, 0x18, 0x28));

    private readonly OverlayWidgetCommands _commands;
    private OverlayWidgetDisplayMode _displayMode;
    private string _id = string.Empty;
    private OverlayWidgetIndicatorViewModel? _indicator;
    private OverlayWidgetInteraction _interaction = OverlayWidgetInteraction.None;
    private OverlayWidgetKind _kind;
    private int _order;
    private int _totalWidgetCount;
    private IReadOnlyList<OverlayWidgetRowViewModel> _rows = Array.Empty<OverlayWidgetRowViewModel>();
    private OverlayWidget? _sourceWidget;
    private string _widgetTitle = string.Empty;

    public OverlayWidgetItemViewModel(OverlayWidgetCommands commands)
    {
        _commands = commands;
        InvokeCommand = new AsyncRelayCommand(() => _commands.Invoke(this));
        MovePreviousCommand = new AsyncRelayCommand(
            execute: () => _commands.MovePrevious(this),
            canExecute: () => CanMovePrevious);
        MoveNextCommand = new AsyncRelayCommand(
            execute: () => _commands.MoveNext(this),
            canExecute: () => CanMoveNext);
        RemoveCommand = new AsyncRelayCommand(() => _commands.Remove(this));
    }

    public IAsyncRelayCommand InvokeCommand { get; }

    public IAsyncRelayCommand MovePreviousCommand { get; }

    public IAsyncRelayCommand MoveNextCommand { get; }

    public IAsyncRelayCommand RemoveCommand { get; }

    public int Order
    {
        get => _order;
        private set
        {
            if (SetProperty(ref _order, value))
            {
                OnPropertyChanged(nameof(CanMovePrevious));
                OnPropertyChanged(nameof(CanMoveNext));
                MovePreviousCommand.NotifyCanExecuteChanged();
                MoveNextCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool CanMovePrevious => _order > 0;

    public bool CanMoveNext => _totalWidgetCount > 0 && _order < _totalWidgetCount - 1;

    public void SetTotalWidgetCount(int totalWidgetCount)
    {
        if (_totalWidgetCount == totalWidgetCount)
        {
            return;
        }

        _totalWidgetCount = totalWidgetCount;
        OnPropertyChanged(nameof(CanMoveNext));
        MoveNextCommand.NotifyCanExecuteChanged();
    }

    public OverlayWidgetKind Kind
    {
        get => _kind;
        private set => SetProperty(ref _kind, value);
    }

    public string Id
    {
        get => _id;
        private set => SetProperty(ref _id, value);
    }

    public string WidgetTitle
    {
        get => _widgetTitle;
        private set => SetProperty(ref _widgetTitle, value);
    }

    public string? CommandTarget => _interaction.Target;

    public OverlayWidgetInteractionKind InteractionKind => _interaction.Kind;

    public bool CanInvoke => InteractionKind switch
    {
        OverlayWidgetInteractionKind.LaunchAction => !string.IsNullOrWhiteSpace(CommandTarget),
        OverlayWidgetInteractionKind.InternetDashboard => true,
        OverlayWidgetInteractionKind.AiChat => true,
        _ => false,
    };

    public bool IsCompact => _displayMode == OverlayWidgetDisplayMode.Compact;

    public double WidgetWidth => OverlayLayoutMetrics.GetWidgetWidth(_displayMode);

    // Toolbar form factor (2026-04-27):
    //   Compact target: shell ≈ 80px (Chrome toolbar + bookmarks band).
    //     Tile 60h + shell-pad 24v ≈ 84.
    //   Standard target: shell ≈ 160px (≈ 2× compact).
    //     Tile 124h + shell-pad 32v = 156.
    public double WidgetMinHeight => IsCompact ? 60 : 124;

    public CornerRadius WidgetCornerRadius => IsCompact ? new CornerRadius(10) : new CornerRadius(14);

    public Thickness WidgetPadding => IsCompact
        ? new Thickness(OverlayLayoutMetrics.CompactTileHorizontalPadding, 8)
        : new Thickness(OverlayLayoutMetrics.StandardTileHorizontalPadding, 14);

    // Tier sizes — toolbar form factor (2026-04-27):
    //   Compact: Label 10 / Value 22 / Secondary 10 (rarely used in compact)
    //   Standard: Label 11 / Value 32 / Secondary 12
    // The bigger Standard value (32px) is deliberate — with double the
    // vertical room the value can dominate, and on Mono it reads as a
    // confident dashboard datum rather than a cramped readout.
    public double TitleFontSize => IsCompact ? 10 : 11;

    public double PrimaryFontSize => IsCompact ? 22 : 32;

    public double SecondaryFontSize => IsCompact ? 10 : 12;

    public IReadOnlyList<OverlayWidgetRowViewModel> Rows
    {
        get => _rows;
        private set => SetProperty(ref _rows, value);
    }

    public OverlayWidgetIndicatorViewModel? Indicator
    {
        get => _indicator;
        private set => SetProperty(ref _indicator, value);
    }

    public bool HasIndicator => Indicator is not null;

    public void Update(OverlayWidget widget, OverlayWidgetDisplayMode displayMode)
    {
        if (ReferenceEquals(_sourceWidget, widget) || (_sourceWidget is not null && _sourceWidget == widget && _displayMode == displayMode))
        {
            return;
        }

        _sourceWidget = widget;

        Id = widget.Id;
        Kind = widget.Kind;
        Order = widget.Order;
        WidgetTitle = widget.Title;
        _interaction = widget.Interaction ?? OverlayWidgetInteraction.None;

        if (_displayMode != displayMode)
        {
            _displayMode = displayMode;
            OnPropertyChanged(nameof(IsCompact));
            OnPropertyChanged(nameof(WidgetWidth));
            OnPropertyChanged(nameof(WidgetMinHeight));
            OnPropertyChanged(nameof(WidgetCornerRadius));
            OnPropertyChanged(nameof(WidgetPadding));
            OnPropertyChanged(nameof(TitleFontSize));
            OnPropertyChanged(nameof(PrimaryFontSize));
            OnPropertyChanged(nameof(SecondaryFontSize));
        }

        ApplyDisplayState();
        OnPropertyChanged(nameof(CommandTarget));
        OnPropertyChanged(nameof(InteractionKind));
        OnPropertyChanged(nameof(CanInvoke));
        OnPropertyChanged(nameof(HasIndicator));
    }

    private void ApplyDisplayState()
    {
        if (_sourceWidget is null)
        {
            Rows = Array.Empty<OverlayWidgetRowViewModel>();
            Indicator = null;
            return;
        }

        var layout = _displayMode == OverlayWidgetDisplayMode.Compact
            ? _sourceWidget.CompactLayout
            : _sourceWidget.StandardLayout;

        var innerContentWidth = OverlayLayoutMetrics.GetWidgetInnerContentWidth(_displayMode);
        Rows = layout.Rows.Select(row => MapRow(row, innerContentWidth)).ToArray();
        Indicator = MapIndicator(layout.TopRightIndicator);
    }

    private static OverlayWidgetRowViewModel MapRow(OverlayWidgetRow row, double innerContentWidth)
    {
        return new OverlayWidgetRowViewModel(row.Components.Select(component => MapComponent(component, innerContentWidth)).ToArray());
    }

    private static OverlayWidgetComponentViewModel MapComponent(OverlayWidgetComponent component, double innerContentWidth)
    {
        return component switch
        {
            OverlayWidgetTextComponent text => MapTextComponent(text),
            OverlayWidgetBadgeComponent badge => MapBadgeComponent(badge),
            OverlayWidgetProgressComponent progress => MapProgressComponent(progress, innerContentWidth),
            _ => new OverlayWidgetSecondaryTextViewModel("?"),
        };
    }

    private static OverlayWidgetProgressElementViewModel MapProgressComponent(
        OverlayWidgetProgressComponent progress,
        double innerContentWidth)
    {
        var fillKey = progress.Tone switch
        {
            OverlayWidgetBadgeTone.Success => OverlayThemeResourceKeys.IndicatorSuccessBackgroundBrush,
            OverlayWidgetBadgeTone.Warning => OverlayThemeResourceKeys.IndicatorWarningBackgroundBrush,
            OverlayWidgetBadgeTone.Danger => OverlayThemeResourceKeys.IndicatorDangerBackgroundBrush,
            OverlayWidgetBadgeTone.Accent => OverlayThemeResourceKeys.BadgeAccentBackgroundBrush,
            _ => OverlayThemeResourceKeys.IndicatorNeutralBackgroundBrush,
        };

        return new OverlayWidgetProgressElementViewModel(
            value: progress.Value,
            totalWidth: innerContentWidth,
            fillBrush: ResolveBrush(fillKey, FallbackWhite),
            trackBrush: ResolveBrush(OverlayThemeResourceKeys.SettingsInputBackgroundBrush, FallbackTransparent));
    }

    private static OverlayWidgetComponentViewModel MapTextComponent(OverlayWidgetTextComponent text)
    {
        return text.Role switch
        {
            OverlayWidgetTextRole.Title => new OverlayWidgetTitleTextViewModel(text.Text),
            OverlayWidgetTextRole.Primary => new OverlayWidgetPrimaryTextViewModel(text.Text),
            OverlayWidgetTextRole.Secondary => new OverlayWidgetSecondaryTextViewModel(text.Text),
            OverlayWidgetTextRole.Label => new OverlayWidgetLabelTextViewModel(text.Text),
            OverlayWidgetTextRole.Value => new OverlayWidgetValueTextViewModel(text.Text),
            _ => new OverlayWidgetSecondaryTextViewModel(text.Text),
        };
    }

    private static OverlayWidgetBadgeElementViewModel MapBadgeComponent(OverlayWidgetBadgeComponent badge)
    {
        var (backgroundKey, foregroundKey) = badge.Tone switch
        {
            OverlayWidgetBadgeTone.Accent => (OverlayThemeResourceKeys.BadgeAccentBackgroundBrush, OverlayThemeResourceKeys.BadgeAccentForegroundBrush),
            OverlayWidgetBadgeTone.Success => (OverlayThemeResourceKeys.BadgeSuccessBackgroundBrush, OverlayThemeResourceKeys.BadgeSuccessForegroundBrush),
            OverlayWidgetBadgeTone.Warning => (OverlayThemeResourceKeys.BadgeWarningBackgroundBrush, OverlayThemeResourceKeys.BadgeWarningForegroundBrush),
            OverlayWidgetBadgeTone.Danger => (OverlayThemeResourceKeys.BadgeDangerBackgroundBrush, OverlayThemeResourceKeys.BadgeDangerForegroundBrush),
            _ => (OverlayThemeResourceKeys.BadgeNeutralBackgroundBrush, OverlayThemeResourceKeys.BadgeNeutralForegroundBrush),
        };

        return new OverlayWidgetBadgeElementViewModel(
            badge.Text,
            ResolveBrush(backgroundKey, FallbackTransparent),
            ResolveBrush(foregroundKey, FallbackWhite));
    }

    private static OverlayWidgetIndicatorViewModel? MapIndicator(OverlayWidgetIndicator? indicator)
    {
        if (indicator is null)
        {
            return null;
        }

        var (backgroundKey, borderKey, foregroundKey) = indicator.Tone switch
        {
            OverlayWidgetIndicatorTone.Success => (OverlayThemeResourceKeys.IndicatorSuccessBackgroundBrush, OverlayThemeResourceKeys.IndicatorSuccessBorderBrush, OverlayThemeResourceKeys.IndicatorSuccessForegroundBrush),
            OverlayWidgetIndicatorTone.Warning => (OverlayThemeResourceKeys.IndicatorWarningBackgroundBrush, OverlayThemeResourceKeys.IndicatorWarningBorderBrush, OverlayThemeResourceKeys.IndicatorWarningForegroundBrush),
            OverlayWidgetIndicatorTone.Danger => (OverlayThemeResourceKeys.IndicatorDangerBackgroundBrush, OverlayThemeResourceKeys.IndicatorDangerBorderBrush, OverlayThemeResourceKeys.IndicatorDangerForegroundBrush),
            _ => (OverlayThemeResourceKeys.IndicatorNeutralBackgroundBrush, OverlayThemeResourceKeys.IndicatorNeutralBorderBrush, OverlayThemeResourceKeys.IndicatorNeutralForegroundBrush),
        };

        var background = ResolveBrush(backgroundKey, FallbackDark);
        var border = ResolveBrush(borderKey, FallbackTransparent);
        var foreground = ResolveBrush(foregroundKey, FallbackWhite);

        return indicator.Visual switch
        {
            OverlayWidgetIndicatorVisual.Warning => new OverlayWidgetIndicatorViewModel(
                background,
                border,
                foreground,
                indicator.ToolTip,
                isDot: false,
                iconPathData: WarningIconPath),
            OverlayWidgetIndicatorVisual.Disconnected => new OverlayWidgetIndicatorViewModel(
                background,
                border,
                foreground,
                indicator.ToolTip,
                isDot: false,
                iconPathData: DisconnectedIconPath),
            _ => new OverlayWidgetIndicatorViewModel(
                background,
                border,
                foreground,
                indicator.ToolTip,
                isDot: true),
        };
    }

    private static IBrush ResolveBrush(string key, IBrush fallback)
    {
        if (Application.Current is { } app
            && app.Resources.TryGetResource(key, app.ActualThemeVariant, out var value)
            && value is IBrush brush)
        {
            return brush;
        }

        return fallback;
    }
}
