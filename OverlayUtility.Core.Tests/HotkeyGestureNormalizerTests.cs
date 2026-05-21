using OverlayUtility.Core.Hotkeys;

namespace OverlayUtility.Core.Tests;

public sealed class HotkeyGestureNormalizerTests
{
    [Theory]
    [InlineData("Ctrl+Start+H", "CTRL+WIN+H")]
    [InlineData(" win + ctrl + h ", "CTRL+WIN+H")]
    [InlineData("Shift+Alt+Ctrl+F12", "CTRL+ALT+SHIFT+F12")]
    public void Normalize_Canonicalizes_Modifiers_And_Key_Order(string gesture, string expected)
    {
        var normalized = HotkeyGestureNormalizer.Normalize(gesture);

        Assert.Equal(expected, normalized);
    }
}
