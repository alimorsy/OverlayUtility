namespace OverlayUtility.Core.Models;

public enum WidgetFetchState
{
    Idle = 0,
    Loading = 1,
    Success = 2,
    Stale = 3,
    Error = 4,
    Unsupported = 5,
}
