namespace OverlayUtility.Core.Models;

public sealed record OverlayWindowFrame
{
    public int X { get; }
    public int Y { get; }
    public int Width { get; }
    public int Height { get; }

    public OverlayWindowFrame(int X, int Y, int Width, int Height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Height);

        this.X = X;
        this.Y = Y;
        this.Width = Width;
        this.Height = Height;
    }

    public bool Contains(OverlayPoint screenPoint)
    {
        return screenPoint.X >= X
            && screenPoint.Y >= Y
            && screenPoint.X < X + Width
            && screenPoint.Y < Y + Height;
    }
}
