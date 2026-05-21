using System;
using System.Runtime.InteropServices;
using System.Text;

namespace OverlayUtility.App.Diagnostics;

/// <summary>
/// Absolute last-resort error surface. If an exception escapes before the DI container is
/// built, there is no <see cref="Core.Diagnostics.IAppErrorReporter"/> yet, no Avalonia
/// dispatcher, no Settings window. This class shows a native platform dialog so the user
/// sees *something* instead of a silent process exit, then returns control to the
/// <c>Main</c> finally block which flushes Serilog and exits.
/// </summary>
internal static class BootstrapFailureDialog
{
    public static void Show(Exception exception)
    {
        var message = BuildMessage(exception);

        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                ShowWindowsMessageBox(message);
                return;
            }
        }
        catch
        {
            // Fall through to the console fallback.
        }

        // Non-Windows or MessageBox failed: the user is probably watching a terminal.
        Console.Error.WriteLine("=== OverlayUtility bootstrap failure ===");
        Console.Error.WriteLine(message);
    }

    private static string BuildMessage(Exception exception)
    {
        var builder = new StringBuilder();
        builder.AppendLine("OverlayUtility failed to start.");
        builder.AppendLine();
        builder.AppendLine("The crash has been logged to:");
        builder.AppendLine(ResolveLogPathHint());
        builder.AppendLine();
        builder.AppendLine("Details:");
        builder.AppendLine(exception.ToString());
        return builder.ToString();
    }

    private static string ResolveLogPathHint()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return System.IO.Path.Combine(localAppData, "OverlayUtility", "logs");
    }

    // Minimal p/invoke for MessageBoxW so we don't take a dependency on WinForms or WPF just
    // for the last-resort dialog.
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int MessageBoxW(IntPtr hWnd, string lpText, string lpCaption, uint uType);

    private const uint MB_OK = 0x00000000;
    private const uint MB_ICONERROR = 0x00000010;
    private const uint MB_SYSTEMMODAL = 0x00001000;

    private static void ShowWindowsMessageBox(string message)
    {
        _ = MessageBoxW(IntPtr.Zero, message, "OverlayUtility", MB_OK | MB_ICONERROR | MB_SYSTEMMODAL);
    }
}
