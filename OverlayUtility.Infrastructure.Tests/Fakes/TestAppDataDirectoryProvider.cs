using OverlayUtility.Core.Interfaces;

namespace OverlayUtility.Infrastructure.Tests.Fakes;

/// <summary>
/// Test double for <see cref="IAppDataDirectoryProvider"/> that points at a caller-supplied
/// temp directory. Previously duplicated inline in 4 test files.
/// </summary>
public sealed class TestAppDataDirectoryProvider : IAppDataDirectoryProvider
{
    private readonly string _appDataDirectory;

    public TestAppDataDirectoryProvider(string appDataDirectory) => _appDataDirectory = appDataDirectory;

    public string GetAppDataDirectory() => _appDataDirectory;
    public string GetDatabasePath() => Path.Combine(_appDataDirectory, "overlayutility-tests.db");

    public string GetScheduledTaskConfigurationDirectory()
    {
        var directory = Path.Combine(_appDataDirectory, "scheduled-tasks");
        Directory.CreateDirectory(directory);
        return directory;
    }

    public string GetReportsDirectory()
    {
        var directory = Path.Combine(_appDataDirectory, "reports");
        Directory.CreateDirectory(directory);
        return directory;
    }

    public string GetLogsDirectory()
    {
        var directory = Path.Combine(_appDataDirectory, "logs");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
