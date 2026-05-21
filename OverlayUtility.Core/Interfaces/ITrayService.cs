namespace OverlayUtility.Core.Interfaces;

public interface ITrayService
{
    bool IsSupported { get; }

    void Initialize();

    void UpdateOverlayVisibility(bool isVisible);

    void Dispose();
}
