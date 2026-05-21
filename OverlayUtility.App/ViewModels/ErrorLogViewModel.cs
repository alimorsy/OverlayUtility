using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;

namespace OverlayUtility.App.ViewModels;

/// <summary>
/// View model for the error log panel on the Diagnostics tab. Subscribes to
/// <see cref="IAppErrorReporter.ErrorReported"/> and mirrors the reporter's recent history
/// into an <see cref="ObservableCollection{T}"/> that the XAML binds to. Also exposes commands
/// to copy the full error list to the clipboard, open the log directory in Explorer, and clear
/// the in-memory history.
/// </summary>
public sealed partial class ErrorLogViewModel : ObservableObject, IDisposable
{
    private readonly IAppErrorReporter _reporter;
    private readonly IAppDataDirectoryProvider _directoryProvider;
    private bool _disposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnacknowledged))]
    private int _unacknowledgedCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasEntries))]
    [NotifyPropertyChangedFor(nameof(HasNoEntries))]
    private int _entryCount;

    public ErrorLogViewModel(IAppErrorReporter reporter, IAppDataDirectoryProvider directoryProvider)
    {
        _reporter = reporter;
        _directoryProvider = directoryProvider;

        Entries = new ObservableCollection<AppErrorEntryViewModel>();
        foreach (var error in _reporter.Recent)
        {
            Entries.Add(new AppErrorEntryViewModel(error));
        }
        EntryCount = Entries.Count;
        UnacknowledgedCount = Entries.Count;

        CopyAllCommand = new RelayCommand(CopyAll, () => EntryCount > 0);
        ClearCommand = new RelayCommand(Clear, () => EntryCount > 0);
        OpenLogDirectoryCommand = new RelayCommand(OpenLogDirectory);
        AcknowledgeCommand = new RelayCommand(() => UnacknowledgedCount = 0);

        _reporter.ErrorReported += OnErrorReported;
    }

    public bool HasUnacknowledged => UnacknowledgedCount > 0;

    public bool HasEntries => EntryCount > 0;

    public bool HasNoEntries => EntryCount == 0;

    public ObservableCollection<AppErrorEntryViewModel> Entries { get; }

    public IRelayCommand CopyAllCommand { get; }

    public IRelayCommand ClearCommand { get; }

    public IRelayCommand OpenLogDirectoryCommand { get; }

    public IRelayCommand AcknowledgeCommand { get; }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _reporter.ErrorReported -= OnErrorReported;
    }

    private void OnErrorReported(object? sender, AppErrorEventArgs e)
    {
        // The reporter raises events from whatever thread caught the exception. Marshal to the
        // UI thread before touching the ObservableCollection, otherwise Avalonia will throw a
        // thread-affinity exception.
        if (Dispatcher.UIThread.CheckAccess())
        {
            ApplyReportedError(e.Error);
        }
        else
        {
            Dispatcher.UIThread.Post(() => ApplyReportedError(e.Error));
        }
    }

    private void ApplyReportedError(AppError error)
    {
        Entries.Insert(0, new AppErrorEntryViewModel(error));
        while (Entries.Count > AppErrorReporterRetainedCount)
        {
            Entries.RemoveAt(Entries.Count - 1);
        }
        EntryCount = Entries.Count;
        UnacknowledgedCount++;
        CopyAllCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
    }

    private void CopyAll()
    {
        var clipboard = Application.Current?.ApplicationLifetime is
            Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime desktop
            ? desktop.MainWindow?.Clipboard
            : null;
        if (clipboard is null)
        {
            return;
        }

        var builder = new StringBuilder();
        foreach (var entry in Entries)
        {
            builder.AppendLine(entry.ToTextBlock());
            builder.AppendLine();
        }

        _ = clipboard.SetTextAsync(builder.ToString());
    }

    private void Clear()
    {
        _reporter.Clear();
        Entries.Clear();
        EntryCount = 0;
        UnacknowledgedCount = 0;
        CopyAllCommand.NotifyCanExecuteChanged();
        ClearCommand.NotifyCanExecuteChanged();
    }

    private void OpenLogDirectory()
    {
        try
        {
            var directory = _directoryProvider.GetLogsDirectory();
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = directory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            // Opening the log folder is a convenience. Surface the failure at Information
            // severity so the user can see why the button did nothing, but do not let the
            // error bubble out of the AsyncRelayCommand continuation.
            _reporter.Report(
                source: nameof(ErrorLogViewModel),
                operation: "Open log directory in file explorer",
                exception: ex,
                severity: ErrorSeverity.Information);
        }
    }

    // Mirror of Infrastructure.Diagnostics.AppErrorReporter.MaxRetainedErrors; duplicated here
    // so the App project doesn't take a reference to Infrastructure-internal constants.
    private const int AppErrorReporterRetainedCount = 200;
}

public sealed partial class AppErrorEntryViewModel : ObservableObject
{
    public AppErrorEntryViewModel(AppError error)
    {
        Error = error;
    }

    public AppError Error { get; }

    public string TimestampLocal => Error.OccurredAtUtc.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public string SeverityLabel => Error.Severity.ToString();

    public string Source => Error.Source;

    public string Operation => Error.Operation;

    public string Message => Error.Message;

    public string? ExceptionType => Error.ExceptionType;

    public string? ExceptionDetail => Error.ExceptionDetail;

    public bool HasException => Error.ExceptionDetail is not null;

    public string ToTextBlock()
    {
        var builder = new StringBuilder();
        builder.Append('[').Append(TimestampLocal).Append(' ').Append(SeverityLabel).Append("] ");
        builder.Append(Source).Append(" / ").Append(Operation).AppendLine();
        builder.AppendLine(Message);
        if (ExceptionDetail is not null)
        {
            builder.AppendLine(ExceptionDetail);
        }
        return builder.ToString();
    }
}
