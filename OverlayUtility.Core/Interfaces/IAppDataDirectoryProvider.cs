namespace OverlayUtility.Core.Interfaces;

public interface IAppDataDirectoryProvider
{
    string GetAppDataDirectory();

    string GetDatabasePath();

    string GetScheduledTaskConfigurationDirectory();

    string GetReportsDirectory();

    string GetLogsDirectory();
}
