using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using OverlayUtility.Core.Models;

namespace OverlayUtility.App.Styling.Glass;

/// <summary>
/// Builds a complete <see cref="OverlayThemeDefinition"/> for a Liquid Glass
/// variant. Every resource key in <see cref="OverlayThemeResourceKeys"/> is
/// populated from a single palette so the look stays consistent across
/// surfaces.
///
/// Both <see cref="OverlayTheme.Default"/> and
/// <see cref="OverlayTheme.LiquidGlass"/> are Liquid Glass variants now —
/// Default ships the dark glass look, LiquidGlass the light glass look —
/// because the rework's purpose is to make the entire app feel like Apple's
/// material regardless of which option the user picks.
/// </summary>
public static class LiquidGlassThemeBuilder
{
    private static readonly IReadOnlyList<WindowTransparencyLevel> AcrylicLevels =
    [
        WindowTransparencyLevel.AcrylicBlur,
        WindowTransparencyLevel.Blur,
        WindowTransparencyLevel.Transparent,
    ];

    public static OverlayThemeDefinition Build(OverlayTheme theme)
    {
        var variant = theme switch
        {
            OverlayTheme.LiquidGlass => LiquidGlassVariant.Light,
            _ => LiquidGlassVariant.Dark,
        };

        var palette = LiquidGlassPalette.ForVariant(variant);
        var resources = BuildResources(palette);

        return new OverlayThemeDefinition(
            Theme: theme,
            RequestedThemeVariant: variant == LiquidGlassVariant.Light ? ThemeVariant.Light : ThemeVariant.Dark,
            Resources: resources,
            WindowTransparencyLevelsByKind: new Dictionary<OverlayThemedWindowKind, IReadOnlyList<WindowTransparencyLevel>>
            {
                [OverlayThemedWindowKind.Overlay] = AcrylicLevels,
                [OverlayThemedWindowKind.Settings] = AcrylicLevels,
                [OverlayThemedWindowKind.Notification] = AcrylicLevels,
                [OverlayThemedWindowKind.Dashboard] = AcrylicLevels,
                [OverlayThemedWindowKind.Chat] = AcrylicLevels,
            });
    }

    private static IReadOnlyDictionary<string, object> BuildResources(LiquidGlassPalette palette)
    {
        var dict = new Dictionary<string, object>(capacity: 96);

        // -- Overlay shell --
        dict[OverlayThemeResourceKeys.OverlayShellMaterial] = LiquidGlassMaterials.CreateAcrylic(palette, GlassElevation.Window);
        dict[OverlayThemeResourceKeys.OverlayShellThicknessBrush] = LiquidGlassMaterials.CreateThicknessGradient(palette, GlassElevation.Window);
        dict[OverlayThemeResourceKeys.OverlayShellLensingBrush] = LiquidGlassMaterials.CreateLensingGradient(palette, GlassElevation.Window);
        dict[OverlayThemeResourceKeys.OverlayShellInnerRimBrush] = LiquidGlassMaterials.CreateInnerRim(palette);
        dict[OverlayThemeResourceKeys.OverlayShellOuterRimBrush] = LiquidGlassMaterials.CreateSpecularRim(palette, GlassElevation.Window);
        dict[OverlayThemeResourceKeys.OverlayShellAmbientHaloBrush] = LiquidGlassMaterials.CreateAmbientHalo(
            palette, centerX: 0.12, centerY: 0.06, radius: 0.95,
            peakAlpha: palette.Variant == LiquidGlassVariant.Light ? (byte)0x36 : (byte)0x28);
        dict[OverlayThemeResourceKeys.OverlayShellShadow] = LiquidGlassMaterials.CreateDropShadowEffect(palette, GlassElevation.Window);
        dict[OverlayThemeResourceKeys.OverlayShellCornerRadius] = new CornerRadius(28);
        dict[OverlayThemeResourceKeys.OverlayShellInnerCornerRadius] = new CornerRadius(27);

        // -- Overlay tile (widgets) --
        dict[OverlayThemeResourceKeys.OverlayTileMaterial] = LiquidGlassMaterials.CreateAcrylic(palette, GlassElevation.Tile);
        dict[OverlayThemeResourceKeys.OverlayTileThicknessBrush] = LiquidGlassMaterials.CreateThicknessGradient(palette, GlassElevation.Tile);
        dict[OverlayThemeResourceKeys.OverlayTileLensingBrush] = LiquidGlassMaterials.CreateLensingGradient(palette, GlassElevation.Tile);
        dict[OverlayThemeResourceKeys.OverlayTileInnerRimBrush] = LiquidGlassMaterials.CreateInnerRim(palette);
        dict[OverlayThemeResourceKeys.OverlayTileOuterRimBrush] = LiquidGlassMaterials.CreateSpecularRim(palette, GlassElevation.Tile);
        dict[OverlayThemeResourceKeys.OverlayTileShadow] = LiquidGlassMaterials.CreateDropShadowEffect(palette, GlassElevation.Tile);
        dict[OverlayThemeResourceKeys.OverlayTileCornerRadius] = new CornerRadius(18);
        dict[OverlayThemeResourceKeys.OverlayTileCompactCornerRadius] = new CornerRadius(14);
        dict[OverlayThemeResourceKeys.OverlayTileTitleBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.TextSecondary, 0xE6);
        dict[OverlayThemeResourceKeys.OverlayTilePrimaryBrush] = LiquidGlassMaterials.Solid(palette.TextPrimary);
        dict[OverlayThemeResourceKeys.OverlayTileSecondaryBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.TextSecondary, 0xCC);

        // -- Tool buttons --
        dict[OverlayThemeResourceKeys.OverlayToolMaterial] = LiquidGlassMaterials.CreateAcrylic(palette, GlassElevation.Tool);
        dict[OverlayThemeResourceKeys.OverlayToolThicknessBrush] = LiquidGlassMaterials.CreateThicknessGradient(palette, GlassElevation.Tool);
        dict[OverlayThemeResourceKeys.OverlayToolLensingBrush] = LiquidGlassMaterials.CreateLensingGradient(palette, GlassElevation.Tool);
        dict[OverlayThemeResourceKeys.OverlayToolInnerRimBrush] = LiquidGlassMaterials.CreateInnerRim(palette);
        dict[OverlayThemeResourceKeys.OverlayToolOuterRimBrush] = LiquidGlassMaterials.CreateSpecularRim(palette, GlassElevation.Tool);
        dict[OverlayThemeResourceKeys.OverlayToolHoverOverlayBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.RimLight, palette.Variant == LiquidGlassVariant.Light ? (byte)0x22 : (byte)0x1C);
        dict[OverlayThemeResourceKeys.OverlayToolPressedOverlayBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.RimLight, palette.Variant == LiquidGlassVariant.Light ? (byte)0x36 : (byte)0x2A);
        dict[OverlayThemeResourceKeys.OverlayToolShadow] = LiquidGlassMaterials.CreateDropShadowEffect(palette, GlassElevation.Tool);
        dict[OverlayThemeResourceKeys.OverlayToolCornerRadius] = new CornerRadius(14);
        dict[OverlayThemeResourceKeys.OverlayToolForegroundBrush] = LiquidGlassMaterials.Solid(palette.TextPrimary);
        dict[OverlayThemeResourceKeys.OverlayToolDangerBrush] = LiquidGlassMaterials.Solid(palette.AccentDanger);

        // -- Settings shell (also dashboard / chat) --
        dict[OverlayThemeResourceKeys.SettingsShellMaterial] = LiquidGlassMaterials.CreateAcrylic(palette, GlassElevation.Sheet);
        dict[OverlayThemeResourceKeys.SettingsShellThicknessBrush] = LiquidGlassMaterials.CreateThicknessGradient(palette, GlassElevation.Sheet);
        dict[OverlayThemeResourceKeys.SettingsShellLensingBrush] = LiquidGlassMaterials.CreateLensingGradient(palette, GlassElevation.Sheet);
        dict[OverlayThemeResourceKeys.SettingsShellInnerRimBrush] = LiquidGlassMaterials.CreateInnerRim(palette);
        dict[OverlayThemeResourceKeys.SettingsShellOuterRimBrush] = LiquidGlassMaterials.CreateSpecularRim(palette, GlassElevation.Sheet);
        dict[OverlayThemeResourceKeys.SettingsShellAmbientHaloBrush] = LiquidGlassMaterials.CreateAmbientHalo(
            palette, centerX: 0.18, centerY: 0.04, radius: 1.05,
            peakAlpha: palette.Variant == LiquidGlassVariant.Light ? (byte)0x32 : (byte)0x24);
        dict[OverlayThemeResourceKeys.SettingsShellShadow] = LiquidGlassMaterials.CreateDropShadowEffect(palette, GlassElevation.Sheet);
        dict[OverlayThemeResourceKeys.SettingsShellCornerRadius] = new CornerRadius(26);
        dict[OverlayThemeResourceKeys.SettingsShellInnerCornerRadius] = new CornerRadius(25);

        // -- Settings cards --
        dict[OverlayThemeResourceKeys.SettingsCardMaterial] = LiquidGlassMaterials.CreateAcrylic(palette, GlassElevation.Card);
        dict[OverlayThemeResourceKeys.SettingsCardThicknessBrush] = LiquidGlassMaterials.CreateThicknessGradient(palette, GlassElevation.Card);
        dict[OverlayThemeResourceKeys.SettingsCardLensingBrush] = LiquidGlassMaterials.CreateLensingGradient(palette, GlassElevation.Card);
        dict[OverlayThemeResourceKeys.SettingsCardInnerRimBrush] = LiquidGlassMaterials.CreateInnerRim(palette);
        dict[OverlayThemeResourceKeys.SettingsCardOuterRimBrush] = LiquidGlassMaterials.CreateSpecularRim(palette, GlassElevation.Card);
        dict[OverlayThemeResourceKeys.SettingsCardShadow] = LiquidGlassMaterials.CreateDropShadowEffect(palette, GlassElevation.Card);
        dict[OverlayThemeResourceKeys.SettingsCardCornerRadius] = new CornerRadius(18);

        // -- Settings inputs --
        dict[OverlayThemeResourceKeys.SettingsInputBackgroundBrush] = LiquidGlassMaterials.SolidWithAlpha(
            palette.RimLight, palette.Variant == LiquidGlassVariant.Light ? (byte)0x60 : (byte)0x14);
        dict[OverlayThemeResourceKeys.SettingsInputBorderBrush] = LiquidGlassMaterials.SolidWithAlpha(
            palette.RimLight, palette.Variant == LiquidGlassVariant.Light ? (byte)0x70 : (byte)0x26);
        dict[OverlayThemeResourceKeys.SettingsInputFocusedBorderBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.AccentPrimary, 0xCC);

        // -- Settings typography --
        dict[OverlayThemeResourceKeys.SettingsPrimaryForegroundBrush] = LiquidGlassMaterials.Solid(palette.TextPrimary);
        dict[OverlayThemeResourceKeys.SettingsSecondaryForegroundBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.TextSecondary, 0xE6);
        dict[OverlayThemeResourceKeys.SettingsMutedForegroundBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.TextMuted, 0xE6);
        dict[OverlayThemeResourceKeys.SettingsAccentForegroundBrush] = LiquidGlassMaterials.Solid(palette.AccentPrimary);
        dict[OverlayThemeResourceKeys.SettingsSectionHeaderBrush] = LiquidGlassMaterials.Solid(palette.TextPrimary);

        // -- Notification --
        dict[OverlayThemeResourceKeys.NotificationMaterial] = LiquidGlassMaterials.CreateAcrylic(palette, GlassElevation.Notification);
        dict[OverlayThemeResourceKeys.NotificationThicknessBrush] = LiquidGlassMaterials.CreateThicknessGradient(palette, GlassElevation.Notification);
        dict[OverlayThemeResourceKeys.NotificationLensingBrush] = LiquidGlassMaterials.CreateLensingGradient(palette, GlassElevation.Notification);
        dict[OverlayThemeResourceKeys.NotificationInnerRimBrush] = LiquidGlassMaterials.CreateInnerRim(palette);
        dict[OverlayThemeResourceKeys.NotificationOuterRimBrush] = LiquidGlassMaterials.CreateSpecularRim(palette, GlassElevation.Notification);
        dict[OverlayThemeResourceKeys.NotificationShadow] = LiquidGlassMaterials.CreateDropShadowEffect(palette, GlassElevation.Notification);
        dict[OverlayThemeResourceKeys.NotificationCornerRadius] = new CornerRadius(20);
        dict[OverlayThemeResourceKeys.NotificationTitleBrush] = LiquidGlassMaterials.Solid(palette.TextPrimary);
        dict[OverlayThemeResourceKeys.NotificationMessageBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.TextSecondary, 0xEE);
        dict[OverlayThemeResourceKeys.NotificationAccentStripBrush] = LiquidGlassMaterials.CreateAccentTint(palette.AccentPrimary, 0xCC, 0x44);

        // -- Badges --
        // The translucent fills sit on top of glass, so they need enough alpha
        // to read but not enough to feel like solid stickers.
        var badgeFillAlpha = palette.Variant == LiquidGlassVariant.Light ? (byte)0x42 : (byte)0x4C;
        var badgeNeutralAlpha = palette.Variant == LiquidGlassVariant.Light ? (byte)0x36 : (byte)0x2E;

        dict[OverlayThemeResourceKeys.BadgeAccentBackgroundBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.AccentPrimary, badgeFillAlpha);
        dict[OverlayThemeResourceKeys.BadgeAccentForegroundBrush] = LiquidGlassMaterials.Solid(palette.Variant == LiquidGlassVariant.Light ? palette.AccentPrimary : palette.TextPrimary);
        dict[OverlayThemeResourceKeys.BadgeSuccessBackgroundBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.StateSuccess, badgeFillAlpha);
        dict[OverlayThemeResourceKeys.BadgeSuccessForegroundBrush] = LiquidGlassMaterials.Solid(palette.Variant == LiquidGlassVariant.Light ? palette.StateSuccess : palette.TextPrimary);
        dict[OverlayThemeResourceKeys.BadgeWarningBackgroundBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.StateWarning, badgeFillAlpha);
        dict[OverlayThemeResourceKeys.BadgeWarningForegroundBrush] = LiquidGlassMaterials.Solid(palette.Variant == LiquidGlassVariant.Light ? palette.StateWarning : palette.TextPrimary);
        dict[OverlayThemeResourceKeys.BadgeDangerBackgroundBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.StateDanger, badgeFillAlpha);
        dict[OverlayThemeResourceKeys.BadgeDangerForegroundBrush] = LiquidGlassMaterials.Solid(palette.Variant == LiquidGlassVariant.Light ? palette.StateDanger : palette.TextPrimary);
        dict[OverlayThemeResourceKeys.BadgeNeutralBackgroundBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.RimLight, badgeNeutralAlpha);
        dict[OverlayThemeResourceKeys.BadgeNeutralForegroundBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.TextPrimary, 0xE6);

        // -- Indicators (top-right dot/icon) --
        dict[OverlayThemeResourceKeys.IndicatorSuccessBackgroundBrush] = LiquidGlassMaterials.Solid(palette.StateSuccess);
        dict[OverlayThemeResourceKeys.IndicatorSuccessBorderBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.StateSuccess, 0x99);
        dict[OverlayThemeResourceKeys.IndicatorSuccessForegroundBrush] = LiquidGlassMaterials.Solid(palette.TextOnAccent);
        dict[OverlayThemeResourceKeys.IndicatorWarningBackgroundBrush] = LiquidGlassMaterials.Solid(palette.StateWarning);
        dict[OverlayThemeResourceKeys.IndicatorWarningBorderBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.StateWarning, 0x99);
        dict[OverlayThemeResourceKeys.IndicatorWarningForegroundBrush] = LiquidGlassMaterials.Solid(Color.Parse("#2A2110"));
        dict[OverlayThemeResourceKeys.IndicatorDangerBackgroundBrush] = LiquidGlassMaterials.Solid(palette.StateDanger);
        dict[OverlayThemeResourceKeys.IndicatorDangerBorderBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.StateDanger, 0x99);
        dict[OverlayThemeResourceKeys.IndicatorDangerForegroundBrush] = LiquidGlassMaterials.Solid(palette.TextOnAccent);
        dict[OverlayThemeResourceKeys.IndicatorNeutralBackgroundBrush] = LiquidGlassMaterials.Solid(palette.StateNeutral);
        dict[OverlayThemeResourceKeys.IndicatorNeutralBorderBrush] = LiquidGlassMaterials.SolidWithAlpha(palette.StateNeutral, 0x99);
        dict[OverlayThemeResourceKeys.IndicatorNeutralForegroundBrush] = LiquidGlassMaterials.Solid(palette.TextOnAccent);

        return dict;
    }
}
