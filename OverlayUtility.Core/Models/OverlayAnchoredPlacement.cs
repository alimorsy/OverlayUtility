namespace OverlayUtility.Core.Models;

public sealed record OverlayAnchoredPlacement
{
    public int RightMargin { get; }
    public int TopMargin { get; }

    public OverlayAnchoredPlacement(int RightMargin, int TopMargin)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(RightMargin);
        ArgumentOutOfRangeException.ThrowIfNegative(TopMargin);

        this.RightMargin = RightMargin;
        this.TopMargin = TopMargin;
    }
}
