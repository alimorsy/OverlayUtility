using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface IGlobalHotkeyService
{
    bool IsSupported { get; }

    event Action<string>? HotkeyPressed;

    Task RegisterAsync(HotkeyBinding binding, CancellationToken cancellationToken);

    Task UnregisterAsync(string bindingId, CancellationToken cancellationToken);
}
