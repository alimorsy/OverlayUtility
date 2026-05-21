using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Tests.Fakes;

/// <summary>
/// Dictionary-backed test double for <see cref="IRunHistoryStore"/>. Each list keeps insertion
/// order; tests that need a specific ordering can sort the returned list themselves.
/// </summary>
public sealed class InMemoryRunHistoryStore : IRunHistoryStore
{
    private readonly List<ReminderHistory> _reminderHistory = new();
    private readonly List<TopicWatcherResult> _topicWatcherResults = new();
    private readonly List<ScheduledTaskRun> _scheduledTaskRuns = new();

    public InMemoryRunHistoryStore SeedTopicWatcherResults(params TopicWatcherResult[] results)
    {
        _topicWatcherResults.AddRange(results);
        return this;
    }

    public Task AppendReminderHistoryAsync(ReminderHistory history, CancellationToken cancellationToken)
    {
        _reminderHistory.Add(history);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ReminderHistory>> GetReminderHistoryAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<ReminderHistory>>(_reminderHistory.ToList());

    public Task<IReadOnlyList<TopicWatcherResult>> GetTopicWatcherResultsAsync(string watcherId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<TopicWatcherResult>>(
            _topicWatcherResults.Where(result => result.WatcherId == watcherId).ToList());

    public Task<IReadOnlyList<TopicWatcherResult>> GetAllTopicWatcherResultsAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<TopicWatcherResult>>(_topicWatcherResults.ToList());

    public Task UpsertTopicWatcherResultAsync(TopicWatcherResult result, CancellationToken cancellationToken)
    {
        var index = _topicWatcherResults.FindIndex(item => item.Id == result.Id);
        if (index >= 0)
        {
            _topicWatcherResults[index] = result;
        }
        else
        {
            _topicWatcherResults.Add(result);
        }

        return Task.CompletedTask;
    }

    public Task AppendScheduledTaskRunAsync(ScheduledTaskRun run, CancellationToken cancellationToken)
    {
        _scheduledTaskRuns.Add(run);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ScheduledTaskRun>> GetScheduledTaskRunsAsync(string taskId, CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<ScheduledTaskRun>>(
            _scheduledTaskRuns.Where(run => run.TaskId == taskId).ToList());
}
