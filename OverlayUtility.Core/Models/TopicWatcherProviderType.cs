namespace OverlayUtility.Core.Models;

/// <summary>
/// External provider a topic watcher polls. Only <see cref="HackerNews"/> is currently
/// implemented; new providers should be added alongside a working implementation rather than
/// as stubs, so the settings UI never lets a user pick an unsupported option.
/// </summary>
public enum TopicWatcherProviderType
{
    HackerNews = 0,
}
