using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface ILaunchActionService
{
    Task<LaunchActionExecutionResult> ExecuteAsync(string actionId, CancellationToken cancellationToken);
}
