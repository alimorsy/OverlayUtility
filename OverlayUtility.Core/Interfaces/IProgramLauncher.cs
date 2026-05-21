using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface IProgramLauncher
{
    Task<LaunchActionExecutionResult> LaunchAsync(LaunchAction action, CancellationToken cancellationToken);
}
