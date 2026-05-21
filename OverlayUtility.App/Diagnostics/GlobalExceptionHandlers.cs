using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using OverlayUtility.Core.Diagnostics;
using System;
using System.Threading.Tasks;

namespace OverlayUtility.App.Diagnostics;

/// <summary>
/// Subscribes to the three unhandled-exception channels that .NET and Avalonia expose and routes
/// every captured failure through <see cref="IAppErrorReporter"/>.
///
/// <para>
/// <see cref="Install"/> hooks the AppDomain and TaskScheduler channels; it is safe to call
/// before Avalonia starts because those APIs are part of the BCL and are already usable.
/// <see cref="InstallDispatcherHook"/> subscribes to <c>Dispatcher.UIThread.UnhandledException</c>
/// and MUST be called from inside <c>App.OnFrameworkInitializationCompleted</c> — subscribing
/// earlier forces a premature static init of the dispatcher that causes Avalonia's main loop
/// to throw <see cref="PlatformNotSupportedException"/> later, taking down the whole app.
/// </para>
///
/// None of these handlers rethrow. The point of Phase B is that the app keeps running and the
/// user sees the failure in the Diagnostics tab instead of a crash dialog.
/// </summary>
internal static class GlobalExceptionHandlers
{
    private static bool _installed;
    private static bool _dispatcherHookInstalled;

    public static void Install(IServiceProvider services)
    {
        if (_installed)
        {
            return;
        }
        _installed = true;

        var reporter = services.GetRequiredService<IAppErrorReporter>();

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            var exception = e.ExceptionObject as Exception
                ?? new InvalidOperationException($"Non-Exception thrown: {e.ExceptionObject}");
            var severity = e.IsTerminating ? ErrorSeverity.Critical : ErrorSeverity.Error;
            reporter.Report(
                source: "AppDomain",
                operation: e.IsTerminating ? "Unhandled exception (terminating)" : "Unhandled exception",
                exception: exception,
                severity: severity);
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            reporter.Report(
                source: "TaskScheduler",
                operation: "Unobserved task exception",
                exception: e.Exception,
                severity: ErrorSeverity.Error);
            // Mark the exception observed so the process is not torn down by the legacy
            // policy flag even if someone flips ThrowUnobservedTaskExceptions on.
            e.SetObserved();
        };

        // Avalonia's UI thread dispatcher hook is registered from App.OnFrameworkInitializationCompleted
        // after the dispatcher is actually running. See App.axaml.cs.
    }

    public static void InstallDispatcherHook(IServiceProvider services)
    {
        if (_dispatcherHookInstalled)
        {
            return;
        }
        _dispatcherHookInstalled = true;

        var reporter = services.GetRequiredService<IAppErrorReporter>();
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            reporter.Report(
                source: "Avalonia.Dispatcher",
                operation: "UI-thread unhandled exception",
                exception: e.Exception,
                severity: ErrorSeverity.Error);
            e.Handled = true;
        };
    }
}
