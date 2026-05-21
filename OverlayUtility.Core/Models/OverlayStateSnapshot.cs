using System;
using System.Collections.Generic;

namespace OverlayUtility.Core.Models;

public sealed record OverlayStateSnapshot(
    OverlayWidgetDisplayMode DisplayMode,
    IReadOnlyList<OverlayWidget> Widgets)
{
    public static OverlayStateSnapshot Initial() => new(
        OverlayWidgetDisplayMode.Standard,
        Array.Empty<OverlayWidget>());
}
