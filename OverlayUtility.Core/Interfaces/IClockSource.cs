using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface IClockSource
{
    ClockSnapshot GetSnapshot();
}
