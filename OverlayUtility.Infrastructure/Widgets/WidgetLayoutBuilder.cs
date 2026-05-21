using OverlayUtility.Core.Models;
using System;

namespace OverlayUtility.Infrastructure.Widgets;

/// <summary>
/// Shared layout helpers for widget providers. Centralises the three-tier tile
/// structure (Eyebrow / Value / Meta) documented in
/// <c>docs/Design/Widgets.md</c> so individual providers don't each re-derive
/// the row scaffolding.
/// </summary>
internal static class WidgetLayoutBuilder
{
    /// <summary>
    /// The canonical three-tier standard layout: eyebrow label, dominant value,
    /// optional meta context. Passing null / empty for <paramref name="meta"/>
    /// drops the meta row.
    /// </summary>
    public static OverlayWidgetLayout BuildStandardLayout(
        string eyebrow,
        string value,
        string? meta = null,
        OverlayWidgetIndicator? indicator = null)
    {
        if (string.IsNullOrEmpty(meta))
        {
            return new OverlayWidgetLayout(
                [
                    new OverlayWidgetRow([new OverlayWidgetTextComponent(eyebrow, OverlayWidgetTextRole.Label)]),
                    new OverlayWidgetRow([new OverlayWidgetTextComponent(value, OverlayWidgetTextRole.Primary)]),
                ],
                indicator);
        }

        return new OverlayWidgetLayout(
            [
                new OverlayWidgetRow([new OverlayWidgetTextComponent(eyebrow, OverlayWidgetTextRole.Label)]),
                new OverlayWidgetRow([new OverlayWidgetTextComponent(value, OverlayWidgetTextRole.Primary)]),
                new OverlayWidgetRow([new OverlayWidgetTextComponent(meta, OverlayWidgetTextRole.Secondary)]),
            ],
            indicator);
    }

    /// <summary>
    /// Standard layout with a Progress rail in place of the Meta text row.
    /// Used by CPU / Memory / Disk / Battery and similar 0→100 widgets.
    /// </summary>
    public static OverlayWidgetLayout BuildStandardLayoutWithProgress(
        string eyebrow,
        string value,
        double progressValue,
        OverlayWidgetBadgeTone progressTone,
        OverlayWidgetIndicator? indicator = null)
    {
        return new OverlayWidgetLayout(
            [
                new OverlayWidgetRow([new OverlayWidgetTextComponent(eyebrow, OverlayWidgetTextRole.Label)]),
                new OverlayWidgetRow([new OverlayWidgetTextComponent(value, OverlayWidgetTextRole.Primary)]),
                new OverlayWidgetRow([new OverlayWidgetProgressComponent(progressValue, progressTone)]),
            ],
            indicator);
    }

    /// <summary>
    /// The canonical two-tier compact layout: short label eyebrow + dominant value.
    /// Compact always drops the meta tier (see docs/Design/Widgets.md §3).
    /// </summary>
    public static OverlayWidgetLayout BuildCompactLayout(
        string label,
        string value,
        OverlayWidgetIndicator? indicator = null)
    {
        return new OverlayWidgetLayout(
            [
                new OverlayWidgetRow([new OverlayWidgetTextComponent(label, OverlayWidgetTextRole.Label)]),
                new OverlayWidgetRow([new OverlayWidgetTextComponent(value, OverlayWidgetTextRole.Value)]),
            ],
            indicator);
    }

    /// <summary>
    /// Maps a 0→100 usage percentage to a semantic tone for rails / badges.
    /// Thresholds are shared across CPU, memory, and anything else that reads
    /// as a "how full is this system resource" signal. Lifting them into one
    /// helper keeps the palette consistent across widgets.
    /// </summary>
    public static OverlayWidgetBadgeTone GetUsageTone(double percent)
    {
        if (percent >= 85) return OverlayWidgetBadgeTone.Danger;
        if (percent >= 60) return OverlayWidgetBadgeTone.Warning;
        return OverlayWidgetBadgeTone.Success;
    }

    public static string Shorten(string value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength];
    }

    public static string CompactClockText(string value)
    {
        return value.Length >= 5 ? value[..5] : value;
    }

    public static string CompactNetworkText(string value)
    {
        if (string.Equals(value, "Offline", StringComparison.OrdinalIgnoreCase))
        {
            return "Off";
        }

        return value.Replace(" ms", "ms", StringComparison.Ordinal);
    }
}
