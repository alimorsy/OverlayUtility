using OverlayUtility.Core.Models;
using System;
using System.Collections.Generic;

namespace OverlayUtility.App.Layout;

/// <summary>
/// Layout metrics for the overlay shell. Every size / spacing / column-count decision
/// the main window needs is centralized here so that the XAML, the view model, and the
/// window-width calculation never drift from each other. If a number changes, change it
/// once here and the rest of the shell follows.
/// </summary>
public static class OverlayLayoutMetrics
{
    public const double MinimumWindowWidth = 320;

    // The control rail is mode-aware. Standard mode uses a 2-col × 3-row
    // grid of 38px buttons (84w × 130h) — that 130-tall control panel was
    // the floor on shell height in the toolbar form factor work, forcing
    // compact mode to ≥130 + padding even though the tile content was 60.
    // Compact mode now uses a 3-col × 2-row grid of 28px buttons
    // (96w × 62h) so the shell can actually reach the 80-px target.
    public const double ControlPanelWidthStandard = 88;
    public const double ControlPanelWidthCompact = 100;
    public const double ControlButtonSize = 38;
    public const double ControlButtonSpacing = 8;
    public const double ControlRowSpacing = 8;
    public const double CompactControlButtonSize = 28;
    public const double CompactControlButtonSpacing = 6;

    /// <summary>
    /// Convenience for callers that don't yet know the mode at compile time.
    /// </summary>
    public static double GetControlPanelWidth(OverlayWidgetDisplayMode displayMode)
    {
        return displayMode == OverlayWidgetDisplayMode.Compact
            ? ControlPanelWidthCompact
            : ControlPanelWidthStandard;
    }

    // OuterHorizontalPadding is the budget reserved for the ShellRoot's
    // horizontal padding in the WindowWidth calculation. It MUST be greater
    // than or equal to the actual Padding on the ShellRoot ContentControl in
    // MainWindow.axaml, otherwise the calculated width is too small and the
    // rightmost widget overflows the shell clip. Current MainWindow.axaml
    // uses Padding="20,16" (40px horizontal); we reserve 56 here for slack
    // covering sub-pixel rounding and an extra visual margin between the
    // rightmost widget and the control rail.
    public const double OuterHorizontalPadding = 56;

    // ColumnSpacing is the gap between the widgets column and the control
    // rail column in the shell layout. Mirrors the inner Grid ColumnSpacing
    // in MainWindow.axaml — keep them in sync.
    public const double ColumnSpacing = 16;

    // A single widget-spacing value applies in both modes. The row-based shell layout
    // in MainWindow.axaml uses this same constant, so the window-width calculation and
    // the rendered layout cannot drift — drift used to clip the rightmost compact tile
    // when the two values disagreed by even a couple of pixels.
    public const double WidgetSpacing = 10;
    public const double RowSpacing = 8;

    // Wrap budgets. Picking these values is a balance between keeping the
    // overlay narrow enough to stay out of the way and keeping widgets big
    // enough to read at a glance.
    //
    // 2026-04-27 toolbar form factor: tile dimensions retuned so the
    // compact mode fits a Chrome-style toolbar+bookmarks band (~80px tall)
    // and standard is exactly twice that vertical space. Widths follow.
    //   Compact: 96w × 60h, max 6 wide → 96*6 + 8*5 + 56 + 16 + 88 = 776
    //   Standard: 132w × 124h, max 5 wide → 132*5 + 10*4 + 56 + 16 + 88 = 860
    public const int MaxStandardColumns = 5;
    public const int MaxCompactColumns = 6;

    public const double CompactTileWidth = 96;
    public const double StandardTileWidth = 132;
    public const double CompactTileHorizontalPadding = 12;
    public const double StandardTileHorizontalPadding = 14;

    public static double GetWidgetWidth(OverlayWidgetDisplayMode displayMode)
    {
        return displayMode == OverlayWidgetDisplayMode.Compact
            ? CompactTileWidth
            : StandardTileWidth;
    }

    /// <summary>
    /// The usable width inside a widget tile after the tile's own horizontal padding.
    /// Used by rail / progress components that need to stretch edge-to-edge but can't
    /// rely on Avalonia's layout-after-measure cycle (the rail is a VM-computed width,
    /// not a UI stretch, because the source data isn't bound to a live layout chain).
    /// </summary>
    public static double GetWidgetInnerContentWidth(OverlayWidgetDisplayMode displayMode)
    {
        return displayMode == OverlayWidgetDisplayMode.Compact
            ? CompactTileWidth - (CompactTileHorizontalPadding * 2)
            : StandardTileWidth - (StandardTileHorizontalPadding * 2);
    }

    public static int GetMaxColumns(OverlayWidgetDisplayMode displayMode)
    {
        return displayMode == OverlayWidgetDisplayMode.Compact
            ? MaxCompactColumns
            : MaxStandardColumns;
    }

    /// <summary>
    /// Visible column count after wrap. One widget uses one column regardless of mode;
    /// more than <see cref="GetMaxColumns"/> widgets wrap onto additional rows so the
    /// column count caps at the max.
    /// </summary>
    public static int GetColumnCount(int widgetCount, OverlayWidgetDisplayMode displayMode)
    {
        if (widgetCount <= 0)
        {
            return 0;
        }

        return Math.Min(widgetCount, GetMaxColumns(displayMode));
    }

    /// <summary>
    /// Number of rows the widgets occupy after wrapping.
    /// </summary>
    public static int GetRowCount(int widgetCount, OverlayWidgetDisplayMode displayMode)
    {
        if (widgetCount <= 0)
        {
            return 0;
        }

        var maxColumns = GetMaxColumns(displayMode);
        return (int)Math.Ceiling((double)widgetCount / maxColumns);
    }

    /// <summary>
    /// Splits a flat widget list into wrapped rows. The last row may be shorter than the
    /// others — callers render each row as an independent horizontal panel.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<T>> PartitionIntoRows<T>(
        IReadOnlyList<T> widgets,
        OverlayWidgetDisplayMode displayMode)
    {
        if (widgets.Count == 0)
        {
            return Array.Empty<IReadOnlyList<T>>();
        }

        var maxColumns = GetMaxColumns(displayMode);
        var rowCount = GetRowCount(widgets.Count, displayMode);
        var rows = new List<IReadOnlyList<T>>(rowCount);

        for (var rowIndex = 0; rowIndex < rowCount; rowIndex++)
        {
            var start = rowIndex * maxColumns;
            var length = Math.Min(maxColumns, widgets.Count - start);
            var row = new List<T>(length);
            for (var i = 0; i < length; i++)
            {
                row.Add(widgets[start + i]);
            }
            rows.Add(row);
        }

        return rows;
    }

    public static double CalculateWindowWidth(int widgetCount, OverlayWidgetDisplayMode displayMode)
    {
        var columns = GetColumnCount(widgetCount, displayMode);
        var widgetsWidth = columns <= 0
            ? 0
            : (columns * GetWidgetWidth(displayMode)) + ((columns - 1) * WidgetSpacing);

        var contentWidth = OuterHorizontalPadding + widgetsWidth + ColumnSpacing + GetControlPanelWidth(displayMode);

        return Math.Max(MinimumWindowWidth, contentWidth);
    }
}
