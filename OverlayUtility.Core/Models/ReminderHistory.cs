namespace OverlayUtility.Core.Models;

public sealed record ReminderHistory(
    string Id,
    string ReminderId,
    DateTimeOffset FiredAtUtc,
    string Message);
