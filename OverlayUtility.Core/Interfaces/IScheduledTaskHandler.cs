using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface IScheduledTaskHandler
{
    ScheduledTaskHandlerKind Kind { get; }

    Task<ScheduledTaskExecutionResult> ExecuteAsync(ScheduledTaskDefinition definition, CancellationToken cancellationToken);
}
