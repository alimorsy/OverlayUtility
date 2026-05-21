using OverlayUtility.Core.Interfaces;

namespace OverlayUtility.Infrastructure.Services;

public sealed class UnsupportedTrayService : ITrayService
{
    public bool IsSupported => false;

    public void Initialize()
    {
    }

    public void UpdateOverlayVisibility(bool isVisible)
    {
    }

    public void Dispose()
    {
    }
}
