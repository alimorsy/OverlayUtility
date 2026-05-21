using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Services;

public sealed class UnsupportedOverlayPeekThroughService : IOverlayPeekThroughService
{
    public bool IsSupported => false;

    public void Update(OverlayPeekTarget target)
    {
    }

    public void Reset()
    {
    }

    public void Dispose()
    {
    }
}
