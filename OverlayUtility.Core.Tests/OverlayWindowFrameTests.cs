using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Tests;

public sealed class OverlayWindowFrameTests
{
    [Fact]
    public void Contains_Returns_True_When_Point_Is_Inside_Frame()
    {
        var frame = new OverlayWindowFrame(100, 50, 320, 180);

        Assert.True(frame.Contains(new OverlayPoint(150, 120)));
    }

    [Fact]
    public void Contains_Returns_False_When_Point_Is_Outside_Frame()
    {
        var frame = new OverlayWindowFrame(100, 50, 320, 180);

        Assert.False(frame.Contains(new OverlayPoint(99, 120)));
        Assert.False(frame.Contains(new OverlayPoint(420, 120)));
        Assert.False(frame.Contains(new OverlayPoint(150, 230)));
    }
}
