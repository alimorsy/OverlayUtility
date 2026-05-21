using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Services;
using OverlayUtility.Infrastructure.Tests.Fakes;

namespace OverlayUtility.Infrastructure.Tests;

public class ReminderSchedulerTests
{
    [Fact]
    public async Task CheckAsync_Disables_OneTime_Reminder_And_Appends_History()
    {
        var runHistory = new InMemoryRunHistoryStore();
        var settings = new InMemorySettingsStore(runHistory).SeedReminders(
            new Reminder(
                Id: "due-reminder",
                Title: "Stretch",
                Message: "Stand up.",
                DueAtUtc: DateTimeOffset.UtcNow.AddMinutes(-1),
                Recurrence: ReminderRecurrence.OneTime,
                Enabled: true,
                LastFiredAtUtc: null));
        var notificationService = new RecordingNotificationService();
        var scheduler = new ReminderScheduler(settings, runHistory, notificationService, NullAppErrorReporter.Instance, TimeProvider.System);

        await scheduler.CheckAsync(CancellationToken.None);

        var reminder = Assert.Single(await settings.GetRemindersAsync(CancellationToken.None));
        Assert.False(reminder.Enabled);
        Assert.NotNull(reminder.LastFiredAtUtc);
        Assert.Single(notificationService.Notifications);
        Assert.Single(await runHistory.GetReminderHistoryAsync(CancellationToken.None));
    }

    [Fact]
    public async Task CheckAsync_Advances_Recurring_Reminder_Into_The_Future()
    {
        var runHistory = new InMemoryRunHistoryStore();
        var settings = new InMemorySettingsStore(runHistory).SeedReminders(
            new Reminder(
                Id: "daily-reminder",
                Title: "Daily",
                Message: "Ping",
                DueAtUtc: DateTimeOffset.UtcNow.AddDays(-2),
                Recurrence: ReminderRecurrence.Daily,
                Enabled: true,
                LastFiredAtUtc: null));
        var scheduler = new ReminderScheduler(settings, runHistory, new RecordingNotificationService(), NullAppErrorReporter.Instance, TimeProvider.System);

        await scheduler.CheckAsync(CancellationToken.None);

        var reminder = Assert.Single(await settings.GetRemindersAsync(CancellationToken.None));
        Assert.True(reminder.Enabled);
        Assert.True(reminder.DueAtUtc > DateTimeOffset.UtcNow);
    }

    private sealed class RecordingNotificationService : INotificationService
    {
        public List<(string Title, string Message)> Notifications { get; } = [];

        public Task NotifyAsync(string title, string message, CancellationToken cancellationToken)
        {
            Notifications.Add((title, message));
            return Task.CompletedTask;
        }
    }
}
