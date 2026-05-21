using OverlayUtility.Core.Interfaces;

namespace OverlayUtility.Infrastructure.Services;

public sealed class UnsupportedAudioOutputService : IAudioOutputService
{
    public bool IsSupported => false;

    public Task ToggleMuteAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
