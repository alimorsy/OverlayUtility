using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OverlayUtility.Infrastructure.Services;

public sealed class ProgramLauncher : IProgramLauncher
{
    public Task<LaunchActionExecutionResult> LaunchAsync(LaunchAction action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var startInfo = BuildStartInfo(action);
            // Process.Start allocates a Process handle that must be disposed; otherwise the
            // handle leaks for the lifetime of the app. UseShellExecute = true still launches
            // the target out-of-process, so disposing the wrapper is safe.
            using var process = Process.Start(startInfo);

            return Task.FromResult(
                LaunchActionExecutionResult.Succeeded(DateTimeOffset.UtcNow));
        }
        // Narrow to the expected process-launch failure families. A broader catch would
        // hide bugs in our own ProcessStartInfo construction. InvalidOperationException
        // covers Process.Start-level precondition failures; Win32Exception covers the
        // CreateProcess/ShellExecute-level OS errors.
        catch (Exception ex) when (ex is Win32Exception
            or InvalidOperationException
            or UnauthorizedAccessException
            or FileNotFoundException
            or DirectoryNotFoundException)
        {
            return Task.FromResult(
                LaunchActionExecutionResult.Failed(ex.Message, DateTimeOffset.UtcNow));
        }
    }

    private static ProcessStartInfo BuildStartInfo(LaunchAction action)
    {
        return action.ActionType switch
        {
            LaunchActionType.Executable => BuildExecutableStartInfo(action),
            LaunchActionType.ShellCommand => BuildShellCommandStartInfo(action),
            LaunchActionType.Url or LaunchActionType.FileOrFolder => new ProcessStartInfo
            {
                FileName = action.Target,
                UseShellExecute = true,
            },
            _ => throw new InvalidOperationException("Unsupported launch action type."),
        };
    }

    private static ProcessStartInfo BuildExecutableStartInfo(LaunchAction action)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = action.Target,
            UseShellExecute = true,
        };

        // ArgumentList lets the runtime handle quoting for each token, which is much safer
        // than concatenating everything into a single string.
        foreach (var argument in SplitArguments(action.Arguments))
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    private static ProcessStartInfo BuildShellCommandStartInfo(LaunchAction action)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                UseShellExecute = true,
            };
            // `/c` runs the rest as a command and exits. The target and arguments are added
            // as separate ArgumentList entries so the runtime quotes them per the CommandLineToArgvW
            // rules rather than splicing them into a single unescaped string.
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add(action.Target);
            foreach (var argument in SplitArguments(action.Arguments))
            {
                startInfo.ArgumentList.Add(argument);
            }

            return startInfo;
        }

        var shellInfo = new ProcessStartInfo
        {
            FileName = "/bin/sh",
            UseShellExecute = false,
        };
        shellInfo.ArgumentList.Add("-c");
        shellInfo.ArgumentList.Add(action.Target);
        foreach (var argument in SplitArguments(action.Arguments))
        {
            shellInfo.ArgumentList.Add(argument);
        }

        return shellInfo;
    }

    private static IEnumerable<string> SplitArguments(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments))
        {
            yield break;
        }

        // Simple whitespace tokenization is deliberately naive: configuration UIs that need
        // quoted arguments should move to a typed argument list in a future iteration. Today's
        // callers pass either empty arguments or a small number of whitespace-separated tokens.
        foreach (var token in arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            yield return token;
        }
    }
}
