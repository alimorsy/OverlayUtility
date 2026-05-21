using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Services;
using OverlayUtility.Infrastructure.Tests.Fakes;

namespace OverlayUtility.Infrastructure.Tests;

public class ScheduledTaskSchedulerTests
{
    [Fact]
    public async Task CheckAsync_Executes_Due_Once_Task_And_Disables_It()
    {
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 4, 7, 10, 0, 0, TimeSpan.Zero));
        var runHistory = new InMemoryRunHistoryStore();
        var settings = new InMemorySettingsStore(runHistory).SeedScheduledTasks(
            new ScheduledTaskDefinition(
                Id: "once-task",
                Name: "One-time task",
                HandlerKind: ScheduledTaskHandlerKind.ConfiguredPromptAi,
                ConfigurationPath: "task.json",
                Enabled: true,
                Schedule: ScheduledTaskSchedule.Once(timeProvider.GetUtcNow().AddMinutes(-10)),
                LastStartedAtUtc: null,
                LastCompletedAtUtc: null,
                LastSucceededAtUtc: null));
        var handler = new RecordingScheduledTaskHandler();
        var scheduler = new ScheduledTaskScheduler(
            [handler],
            settings,
            runHistory,
            timeProvider,
            NullAppErrorReporter.Instance);

        await scheduler.CheckAsync(CancellationToken.None);

        Assert.Single(handler.Executions);

        var updatedTask = Assert.Single(await settings.GetScheduledTasksAsync(CancellationToken.None));
        Assert.False(updatedTask.Enabled);
        Assert.NotNull(updatedTask.LastStartedAtUtc);
        Assert.NotNull(updatedTask.LastCompletedAtUtc);
        Assert.NotNull(updatedTask.LastSucceededAtUtc);

        var run = Assert.Single(await runHistory.GetScheduledTaskRunsAsync("once-task", CancellationToken.None));
        Assert.True(run.Success);
    }

    [Fact]
    public async Task CheckAsync_Executes_Daily_Task_Only_Once_Per_Day()
    {
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 4, 7, 14, 0, 0, TimeSpan.Zero));
        var runHistory = new InMemoryRunHistoryStore();
        var settings = new InMemorySettingsStore(runHistory).SeedScheduledTasks(
            new ScheduledTaskDefinition(
                Id: "daily-task",
                Name: "Daily task",
                HandlerKind: ScheduledTaskHandlerKind.ConfiguredPromptAi,
                ConfigurationPath: "daily.json",
                Enabled: true,
                Schedule: ScheduledTaskSchedule.DailyAt(TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZoneInfo.Local).DateTime.AddHours(-1))),
                LastStartedAtUtc: null,
                LastCompletedAtUtc: null,
                LastSucceededAtUtc: null));
        var handler = new RecordingScheduledTaskHandler();
        var scheduler = new ScheduledTaskScheduler(
            [handler],
            settings,
            runHistory,
            timeProvider,
            NullAppErrorReporter.Instance);

        await scheduler.CheckAsync(CancellationToken.None);
        await scheduler.CheckAsync(CancellationToken.None);

        Assert.Single(handler.Executions);
        Assert.Single(await runHistory.GetScheduledTaskRunsAsync("daily-task", CancellationToken.None));

        timeProvider.Advance(TimeSpan.FromDays(1));
        await scheduler.CheckAsync(CancellationToken.None);

        Assert.Equal(2, handler.Executions.Count);
        Assert.Equal(2, (await runHistory.GetScheduledTaskRunsAsync("daily-task", CancellationToken.None)).Count);
    }

    [Fact]
    public async Task CheckAsync_Records_Missing_Handler_As_Failed_Run()
    {
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 4, 7, 10, 0, 0, TimeSpan.Zero));
        var runHistory = new InMemoryRunHistoryStore();
        var settings = new InMemorySettingsStore(runHistory).SeedScheduledTasks(
            new ScheduledTaskDefinition(
                Id: "missing-handler",
                Name: "Missing handler",
                HandlerKind: ScheduledTaskHandlerKind.ConfiguredPromptAi,
                ConfigurationPath: "task.json",
                Enabled: true,
                Schedule: ScheduledTaskSchedule.Once(timeProvider.GetUtcNow().AddMinutes(-1)),
                LastStartedAtUtc: null,
                LastCompletedAtUtc: null,
                LastSucceededAtUtc: null));
        var scheduler = new ScheduledTaskScheduler(
            [],
            settings,
            runHistory,
            timeProvider,
            NullAppErrorReporter.Instance);

        await scheduler.CheckAsync(CancellationToken.None);

        var run = Assert.Single(await runHistory.GetScheduledTaskRunsAsync("missing-handler", CancellationToken.None));
        Assert.False(run.Success);
        Assert.Contains("No scheduled-task handler", run.Summary);
    }

    private sealed class RecordingScheduledTaskHandler : IScheduledTaskHandler
    {
        public List<string> Executions { get; } = [];

        public ScheduledTaskHandlerKind Kind => ScheduledTaskHandlerKind.ConfiguredPromptAi;

        public Task<ScheduledTaskExecutionResult> ExecuteAsync(
            ScheduledTaskDefinition definition,
            CancellationToken cancellationToken)
        {
            Executions.Add(definition.Id);
            return Task.FromResult(new ScheduledTaskExecutionResult(true, $"Executed {definition.Name}."));
        }
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public FakeTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return _utcNow;
        }

        public void Advance(TimeSpan amount)
        {
            _utcNow = _utcNow.Add(amount);
        }
    }
}
