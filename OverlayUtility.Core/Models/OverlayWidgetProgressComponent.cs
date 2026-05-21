namespace OverlayUtility.Core.Models;

/// <summary>
/// A progress rail component — a horizontally-filled rounded bar showing a 0→1
/// value against a semantic tone. Used anywhere a widget wants to communicate
/// "how full is this?" visually instead of numerically (CPU load, memory usage,
/// disk fill, battery level). The rendering layer colors the fill based on
/// <see cref="Tone"/> via the theme palette — providers only produce semantic
/// tones and never reach for brushes.
/// </summary>
public sealed record OverlayWidgetProgressComponent(
    double Value,
    OverlayWidgetBadgeTone Tone) : OverlayWidgetComponent;
