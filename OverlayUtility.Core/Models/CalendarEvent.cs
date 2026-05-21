namespace OverlayUtility.Core.Models;

public sealed record CalendarEvent(
    string Id,
    string Title,
    DateTimeOffset StartUtc,
    DateTimeOffset? EndUtc,
    string? Description);
