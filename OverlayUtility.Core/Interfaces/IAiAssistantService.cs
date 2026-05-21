using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface IAiAssistantService
{
    AiAssistantStatusSnapshot GetStatus();

    Task<AiAssistantResponse> SendAsync(AiAssistantRequest request, CancellationToken cancellationToken);
}
