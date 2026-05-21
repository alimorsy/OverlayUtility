namespace OverlayUtility.App.Styling.Aperture;

/// <summary>
/// Theme variant discriminator for the Aperture design system. Mirrors
/// <see cref="OverlayUtility.App.Styling.Glass.LiquidGlassVariant"/> during the
/// migration so the two systems can coexist in the same theme pipeline.
/// </summary>
public enum ApertureVariant
{
    Dark = 0,
    Light = 1,
}
