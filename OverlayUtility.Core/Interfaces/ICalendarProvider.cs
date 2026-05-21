using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface ICalendarProvider
{
    Task<IReadOnlyList<CalendarEvent>> GetUpcomingEventsAsync(DateTimeOffset fromUtc, CancellationToken cancellationToken);
}
