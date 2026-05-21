using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Infrastructure.Services;

public sealed class UnsupportedGlobalHotkeyService : IGlobalHotkeyService
{
    public bool IsSupported => false;

    public event Action<string>? HotkeyPressed
    {
        add { }
        remove { }
    }

    public Task RegisterAsync(HotkeyBinding binding, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }

    public Task UnregisterAsync(string bindingId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
