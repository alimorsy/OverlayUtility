using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Services;

public sealed class SystemClockSource : IClockSource
{
    private readonly TimeProvider _timeProvider;

    public SystemClockSource(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public ClockSnapshot GetSnapshot()
    {
        return new ClockSnapshot(_timeProvider.GetLocalNow());
    }
}
