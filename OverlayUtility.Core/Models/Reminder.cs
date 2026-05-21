namespace OverlayUtility.Core.Models;

public sealed record Reminder(
    string Id,
    string Title,
    string Message,
    DateTimeOffset DueAtUtc,
    ReminderRecurrence Recurrence,
    bool Enabled,
    DateTimeOffset? LastFiredAtUtc);
