using Avalonia.Media;

namespace OverlayUtility.App.Styling.Glass;

/// <summary>
/// A typed Liquid Glass palette. Holds the load-bearing colors for one variant
/// (Dark or Light) so the rest of the styling pipeline can derive every brush,
/// gradient, and shadow from a single source of truth.
/// </summary>
public sealed record LiquidGlassPalette(
    LiquidGlassVariant Variant,
    Color BaseTint,
    Color RimLight,
    Color RimShadow,
    Color HighlightWarm,
    Color HighlightCool,
    Color ShadowAmbient,
    Color ShadowContact,
    Color TextPrimary,
    Color TextSecondary,
    Color TextMuted,
    Color TextOnAccent,
    Color AccentPrimary,
    Color AccentDanger,
    Color StateSuccess,
    Color StateWarning,
    Color StateDanger,
    Color StateNeutral)
{
    public static LiquidGlassPalette Dark { get; } = new(
        Variant: LiquidGlassVariant.Dark,
        BaseTint: Color.Parse("#0E1422"),
        RimLight: Color.Parse("#FFFFFF"),
        RimShadow: Color.Parse("#000814"),
        HighlightWarm: Color.Parse("#FFFFFF"),
        HighlightCool: Color.Parse("#7FB7FF"),
        ShadowAmbient: Color.Parse("#000000"),
        ShadowContact: Color.Parse("#000814"),
        TextPrimary: Color.Parse("#F4F8FF"),
        TextSecondary: Color.Parse("#C9D6E8"),
        TextMuted: Color.Parse("#8AA0BD"),
        TextOnAccent: Color.Parse("#FFFFFF"),
        AccentPrimary: Color.Parse("#3B82FF"),
        AccentDanger: Color.Parse("#FF6E72"),
        StateSuccess: Color.Parse("#5BD17B"),
        StateWarning: Color.Parse("#F5C557"),
        StateDanger: Color.Parse("#FF6B6E"),
        StateNeutral: Color.Parse("#A4B6CC"));

    public static LiquidGlassPalette Light { get; } = new(
        Variant: LiquidGlassVariant.Light,
        BaseTint: Color.Parse("#FFFFFF"),
        RimLight: Color.Parse("#FFFFFF"),
        RimShadow: Color.Parse("#0F1A2E"),
        HighlightWarm: Color.Parse("#FFFFFF"),
        HighlightCool: Color.Parse("#6FA8FF"),
        ShadowAmbient: Color.Parse("#0A172A"),
        ShadowContact: Color.Parse("#0A172A"),
        TextPrimary: Color.Parse("#0E1B30"),
        TextSecondary: Color.Parse("#3A4E68"),
        TextMuted: Color.Parse("#6A7C92"),
        TextOnAccent: Color.Parse("#FFFFFF"),
        AccentPrimary: Color.Parse("#1F6BFF"),
        AccentDanger: Color.Parse("#C92F2F"),
        StateSuccess: Color.Parse("#1B9E4B"),
        StateWarning: Color.Parse("#B97C0A"),
        StateDanger: Color.Parse("#C92F2F"),
        StateNeutral: Color.Parse("#5C7290"));

    public static LiquidGlassPalette ForVariant(LiquidGlassVariant variant) => variant switch
    {
        LiquidGlassVariant.Light => Light,
        _ => Dark,
    };
}
