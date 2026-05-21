namespace OverlayUtility.App.Styling;

/// <summary>
/// Names of the dynamic resources that XAML and code-behind look up to render
/// Liquid Glass surfaces. Each "surface" (shell, tile, tool, card, settings,
/// notification) has the same set of layered tokens so the visual language
/// stays consistent across windows.
///
/// The seven layered tokens per surface are:
///   * Material — the compositor acrylic backdrop
///   * Thickness — the vertical fill gradient
///   * Lensing — the diagonal "refraction" fill
///   * InnerRim — fake inset shadow stroke
///   * OuterRim — specular highlight stroke
///   * AmbientHalo — corner glow for the bigger surfaces
///   * Shadow — the two-stack BoxShadows used as drop shadow
///   * CornerRadius / InnerCornerRadius — concentric radii
/// </summary>
public static class OverlayThemeResourceKeys
{
    // Overlay shell (MainWindow chrome)
    public const string OverlayShellMaterial = nameof(OverlayShellMaterial);
    public const string OverlayShellThicknessBrush = nameof(OverlayShellThicknessBrush);
    public const string OverlayShellLensingBrush = nameof(OverlayShellLensingBrush);
    public const string OverlayShellInnerRimBrush = nameof(OverlayShellInnerRimBrush);
    public const string OverlayShellOuterRimBrush = nameof(OverlayShellOuterRimBrush);
    public const string OverlayShellAmbientHaloBrush = nameof(OverlayShellAmbientHaloBrush);
    public const string OverlayShellShadow = nameof(OverlayShellShadow);
    public const string OverlayShellCornerRadius = nameof(OverlayShellCornerRadius);
    public const string OverlayShellInnerCornerRadius = nameof(OverlayShellInnerCornerRadius);

    // Overlay tiles (widgets inside the shell)
    public const string OverlayTileMaterial = nameof(OverlayTileMaterial);
    public const string OverlayTileThicknessBrush = nameof(OverlayTileThicknessBrush);
    public const string OverlayTileLensingBrush = nameof(OverlayTileLensingBrush);
    public const string OverlayTileInnerRimBrush = nameof(OverlayTileInnerRimBrush);
    public const string OverlayTileOuterRimBrush = nameof(OverlayTileOuterRimBrush);
    public const string OverlayTileShadow = nameof(OverlayTileShadow);
    public const string OverlayTileCornerRadius = nameof(OverlayTileCornerRadius);
    public const string OverlayTileCompactCornerRadius = nameof(OverlayTileCompactCornerRadius);

    // Tile typography
    public const string OverlayTileTitleBrush = nameof(OverlayTileTitleBrush);
    public const string OverlayTilePrimaryBrush = nameof(OverlayTilePrimaryBrush);
    public const string OverlayTileSecondaryBrush = nameof(OverlayTileSecondaryBrush);

    // Tool buttons (the control rail)
    public const string OverlayToolMaterial = nameof(OverlayToolMaterial);
    public const string OverlayToolThicknessBrush = nameof(OverlayToolThicknessBrush);
    public const string OverlayToolLensingBrush = nameof(OverlayToolLensingBrush);
    public const string OverlayToolInnerRimBrush = nameof(OverlayToolInnerRimBrush);
    public const string OverlayToolOuterRimBrush = nameof(OverlayToolOuterRimBrush);
    public const string OverlayToolHoverOverlayBrush = nameof(OverlayToolHoverOverlayBrush);
    public const string OverlayToolPressedOverlayBrush = nameof(OverlayToolPressedOverlayBrush);
    public const string OverlayToolShadow = nameof(OverlayToolShadow);
    public const string OverlayToolCornerRadius = nameof(OverlayToolCornerRadius);
    public const string OverlayToolForegroundBrush = nameof(OverlayToolForegroundBrush);
    public const string OverlayToolDangerBrush = nameof(OverlayToolDangerBrush);

    // Settings shell (also used by Dashboard / Chat as their window chrome)
    public const string SettingsShellMaterial = nameof(SettingsShellMaterial);
    public const string SettingsShellThicknessBrush = nameof(SettingsShellThicknessBrush);
    public const string SettingsShellLensingBrush = nameof(SettingsShellLensingBrush);
    public const string SettingsShellInnerRimBrush = nameof(SettingsShellInnerRimBrush);
    public const string SettingsShellOuterRimBrush = nameof(SettingsShellOuterRimBrush);
    public const string SettingsShellAmbientHaloBrush = nameof(SettingsShellAmbientHaloBrush);
    public const string SettingsShellShadow = nameof(SettingsShellShadow);
    public const string SettingsShellCornerRadius = nameof(SettingsShellCornerRadius);
    public const string SettingsShellInnerCornerRadius = nameof(SettingsShellInnerCornerRadius);

    // Settings cards (panels inside the shell)
    public const string SettingsCardMaterial = nameof(SettingsCardMaterial);
    public const string SettingsCardThicknessBrush = nameof(SettingsCardThicknessBrush);
    public const string SettingsCardLensingBrush = nameof(SettingsCardLensingBrush);
    public const string SettingsCardInnerRimBrush = nameof(SettingsCardInnerRimBrush);
    public const string SettingsCardOuterRimBrush = nameof(SettingsCardOuterRimBrush);
    public const string SettingsCardShadow = nameof(SettingsCardShadow);
    public const string SettingsCardCornerRadius = nameof(SettingsCardCornerRadius);

    // Settings input panels (text boxes, list items)
    public const string SettingsInputBackgroundBrush = nameof(SettingsInputBackgroundBrush);
    public const string SettingsInputBorderBrush = nameof(SettingsInputBorderBrush);
    public const string SettingsInputFocusedBorderBrush = nameof(SettingsInputFocusedBorderBrush);

    // Settings typography
    public const string SettingsPrimaryForegroundBrush = nameof(SettingsPrimaryForegroundBrush);
    public const string SettingsSecondaryForegroundBrush = nameof(SettingsSecondaryForegroundBrush);
    public const string SettingsMutedForegroundBrush = nameof(SettingsMutedForegroundBrush);
    public const string SettingsAccentForegroundBrush = nameof(SettingsAccentForegroundBrush);
    public const string SettingsSectionHeaderBrush = nameof(SettingsSectionHeaderBrush);

    // Notification toast
    public const string NotificationMaterial = nameof(NotificationMaterial);
    public const string NotificationThicknessBrush = nameof(NotificationThicknessBrush);
    public const string NotificationLensingBrush = nameof(NotificationLensingBrush);
    public const string NotificationInnerRimBrush = nameof(NotificationInnerRimBrush);
    public const string NotificationOuterRimBrush = nameof(NotificationOuterRimBrush);
    public const string NotificationShadow = nameof(NotificationShadow);
    public const string NotificationCornerRadius = nameof(NotificationCornerRadius);
    public const string NotificationTitleBrush = nameof(NotificationTitleBrush);
    public const string NotificationMessageBrush = nameof(NotificationMessageBrush);
    public const string NotificationAccentStripBrush = nameof(NotificationAccentStripBrush);

    // Badge tones (used inside widgets)
    public const string BadgeAccentBackgroundBrush = nameof(BadgeAccentBackgroundBrush);
    public const string BadgeAccentForegroundBrush = nameof(BadgeAccentForegroundBrush);
    public const string BadgeSuccessBackgroundBrush = nameof(BadgeSuccessBackgroundBrush);
    public const string BadgeSuccessForegroundBrush = nameof(BadgeSuccessForegroundBrush);
    public const string BadgeWarningBackgroundBrush = nameof(BadgeWarningBackgroundBrush);
    public const string BadgeWarningForegroundBrush = nameof(BadgeWarningForegroundBrush);
    public const string BadgeDangerBackgroundBrush = nameof(BadgeDangerBackgroundBrush);
    public const string BadgeDangerForegroundBrush = nameof(BadgeDangerForegroundBrush);
    public const string BadgeNeutralBackgroundBrush = nameof(BadgeNeutralBackgroundBrush);
    public const string BadgeNeutralForegroundBrush = nameof(BadgeNeutralForegroundBrush);

    // Status indicators (top-right dot/icon on widgets)
    public const string IndicatorSuccessBackgroundBrush = nameof(IndicatorSuccessBackgroundBrush);
    public const string IndicatorSuccessBorderBrush = nameof(IndicatorSuccessBorderBrush);
    public const string IndicatorSuccessForegroundBrush = nameof(IndicatorSuccessForegroundBrush);
    public const string IndicatorWarningBackgroundBrush = nameof(IndicatorWarningBackgroundBrush);
    public const string IndicatorWarningBorderBrush = nameof(IndicatorWarningBorderBrush);
    public const string IndicatorWarningForegroundBrush = nameof(IndicatorWarningForegroundBrush);
    public const string IndicatorDangerBackgroundBrush = nameof(IndicatorDangerBackgroundBrush);
    public const string IndicatorDangerBorderBrush = nameof(IndicatorDangerBorderBrush);
    public const string IndicatorDangerForegroundBrush = nameof(IndicatorDangerForegroundBrush);
    public const string IndicatorNeutralBackgroundBrush = nameof(IndicatorNeutralBackgroundBrush);
    public const string IndicatorNeutralBorderBrush = nameof(IndicatorNeutralBorderBrush);
    public const string IndicatorNeutralForegroundBrush = nameof(IndicatorNeutralForegroundBrush);
}
