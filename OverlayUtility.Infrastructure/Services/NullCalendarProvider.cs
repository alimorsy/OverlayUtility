using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Services;

public sealed class NullCalendarProvider : ICalendarProvider
{
    public Task<IReadOnlyList<CalendarEvent>> GetUpcomingEventsAsync(DateTimeOffset fromUtc, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<CalendarEvent>>(Array.Empty<CalendarEvent>());
    }
}
