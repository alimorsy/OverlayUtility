using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Tests;

public class OverlayPreferencesTests
{
    [Fact]
    public void Default_Returns_Visible_Anchored_Standard_State()
    {
        var preferences = OverlayPreferences.Default();

        Assert.True(preferences.IsVisible);
        Assert.True(preferences.WindowState.IsAnchored);
        Assert.Equal(OverlayWidgetDisplayMode.Standard, preferences.DisplayMode);
        Assert.Equal(OverlayTheme.Default, preferences.Theme);
    }
}
