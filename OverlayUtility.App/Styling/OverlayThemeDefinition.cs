using Avalonia.Styling;

namespace OverlayUtility.App.Styling;

public sealed record OverlayThemeDefinition(
    OverlayUtility.Core.Models.OverlayTheme Theme,
    ThemeVariant RequestedThemeVariant,
    IReadOnlyDictionary<string, object> Resources,
    IReadOnlyDictionary<OverlayThemedWindowKind, IReadOnlyList<Avalonia.Controls.WindowTransparencyLevel>> WindowTransparencyLevelsByKind);
