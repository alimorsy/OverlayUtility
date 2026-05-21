using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Tests.Fakes;

/// <summary>
/// Unsupported/stub platform services for tests. Previously duplicated inline in 3 test files.
/// </summary>
public sealed class StubGlobalHotkeyService : IGlobalHotkeyService
{
    public bool IsSupported => false;
    public event Action<string>? HotkeyPressed { add { } remove { } }
    public Task RegisterAsync(HotkeyBinding binding, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task UnregisterAsync(string bindingId, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class StubTrayService : ITrayService
{
    public bool IsSupported => false;
    public void Initialize() { }
    public void UpdateOverlayVisibility(bool isVisible) { }
    public void Dispose() { }
}

public sealed class StubAudioOutputService : IAudioOutputService
{
    public bool IsSupported => false;
    public Task ToggleMuteAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
