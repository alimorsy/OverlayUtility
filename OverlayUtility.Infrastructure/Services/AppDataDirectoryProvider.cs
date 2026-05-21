using OverlayUtility.Core.Interfaces;

namespace OverlayUtility.Infrastructure.Services;

public sealed class AppDataDirectoryProvider : IAppDataDirectoryProvider
{
    public string GetAppDataDirectory()
    {
        // Environment.GetFolderPath can return an empty string on unusual Linux configurations
        // where no LocalApplicationData folder is configured (headless users, sandbox containers,
        // etc.). Fail loudly with a message that explains what the user can set to recover,
        // instead of letting Path.Combine silently produce a relative path and write the DB
        // into the current working directory.
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            throw new InvalidOperationException(
                "Unable to resolve the user's LocalApplicationData folder. Set the XDG_DATA_HOME or LOCALAPPDATA environment variable and restart the app.");
        }

        var directory = Path.Combine(localAppData, "OverlayUtility");
        Directory.CreateDirectory(directory);
        return directory;
    }

    public string GetDatabasePath()
    {
        return Path.Combine(GetAppDataDirectory(), "overlayutility.db");
    }

    public string GetScheduledTaskConfigurationDirectory()
    {
        var directory = Path.Combine(GetAppDataDirectory(), "scheduled-tasks");
        Directory.CreateDirectory(directory);
        return directory;
    }

    public string GetReportsDirectory()
    {
        var directory = Path.Combine(GetAppDataDirectory(), "reports");
        Directory.CreateDirectory(directory);
        return directory;
    }

    public string GetLogsDirectory()
    {
        var directory = Path.Combine(GetAppDataDirectory(), "logs");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
