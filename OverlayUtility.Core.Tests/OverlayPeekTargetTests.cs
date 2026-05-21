using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Tests;

public sealed class OverlayPeekTargetTests
{
    [Fact]
    public void NativeHandle_Is_Typed_As_Object_To_Keep_Core_Platform_Neutral()
    {
        // The goal of the refactor was to remove IntPtr from the Core contract. An `object`
        // handle means Core builds on Linux/Mac without carrying Win32 types, and platform
        // implementations pattern-match to their native representation.
        var property = typeof(OverlayPeekTarget).GetProperty(nameof(OverlayPeekTarget.NativeHandle));

        Assert.NotNull(property);
        Assert.Equal(typeof(object), property!.PropertyType);
    }

    [Fact]
    public void Target_Carries_Frame_And_Visibility_Flag()
    {
        var frame = new OverlayWindowFrame(10, 20, 300, 180);
        var target = new OverlayPeekTarget(NativeHandle: "platform-handle", Frame: frame, IsVisible: true);

        Assert.Equal(frame, target.Frame);
        Assert.True(target.IsVisible);
        Assert.Equal("platform-handle", target.NativeHandle);
    }
}
