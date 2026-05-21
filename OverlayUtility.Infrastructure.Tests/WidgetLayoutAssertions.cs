using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Tests;

/// <summary>
/// Test helpers for asserting against <see cref="OverlayWidgetLayout"/> content.
/// Widgets no longer carry flat PrimaryText/SecondaryText — assertions have to walk the layout.
/// </summary>
internal static class WidgetLayoutAssertions
{
    public static string GetTextByRole(OverlayWidgetLayout layout, OverlayWidgetTextRole role)
    {
        foreach (var row in layout.Rows)
        {
            foreach (var component in row.Components)
            {
                if (component is OverlayWidgetTextComponent text && text.Role == role)
                {
                    return text.Text;
                }
            }
        }

        return string.Empty;
    }

    public static string GetStandardPrimary(this OverlayWidget widget)
        => GetTextByRole(widget.StandardLayout, OverlayWidgetTextRole.Primary);

    public static string GetStandardSecondary(this OverlayWidget widget)
        => GetTextByRole(widget.StandardLayout, OverlayWidgetTextRole.Secondary);
}
