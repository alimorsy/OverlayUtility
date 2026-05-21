namespace OverlayUtility.Core.Interfaces;

public interface IAudioOutputService
{
    bool IsSupported { get; }

    Task ToggleMuteAsync(CancellationToken cancellationToken);
}
