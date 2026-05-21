using Avalonia.Media;
using System;

namespace OverlayUtility.App.ViewModels;

/// <summary>
/// Progress-rail element used inside a widget body. Carries the already-resolved
/// fill and track brushes from the theme so the XAML can bind directly. The view
/// model also computes <see cref="FillWidth"/> up front — Avalonia does not offer
/// a "fraction of parent width" binding primitive, and the rail lives inside a
/// non-layout data template, so we size the filled portion in the view model based
/// on the tile's known inner content width and the progress value.
/// </summary>
public sealed class OverlayWidgetProgressElementViewModel : OverlayWidgetComponentViewModel
{
    public OverlayWidgetProgressElementViewModel(
        double value,
        double totalWidth,
        IBrush fillBrush,
        IBrush trackBrush)
    {
        Value = Math.Clamp(value, 0d, 1d);
        TotalWidth = Math.Max(0, totalWidth);
        FillWidth = TotalWidth * Value;
        FillBrush = fillBrush;
        TrackBrush = trackBrush;
    }

    public double Value { get; }

    public double TotalWidth { get; }

    public double FillWidth { get; }

    public IBrush FillBrush { get; }

    public IBrush TrackBrush { get; }
}
