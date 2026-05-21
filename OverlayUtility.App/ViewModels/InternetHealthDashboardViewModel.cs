using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.App.ViewModels;

public sealed partial class InternetHealthDashboardViewModel : ObservableObject, IDisposable
{
    private readonly IInternetProbeService _internetProbeService;
    private readonly IOverlayStateStore _overlayStateStore;
    private string _consecutiveDropText = "0";
    private string _currentLatencyText = "--";
    private string _currentStatusText = "Waiting for probe data.";
    private string _dropPercentageText = "0.0%";
    private string _droppedProbeCountText = "0";
    private string _lastFifteenMinutesAverageText = "--";
    private string _lastHourAverageText = "--";
    private string _lastMinuteAverageText = "--";
    private string _lastProbeText = "Never";
    private string _lastSuccessfulProbeText = "Never";
    private string _lifetimeAverageText = "--";
    private string _probeKey = string.Empty;
    private string _target = "--";
    private string _widgetTitle = "Internet Health";

    public InternetHealthDashboardViewModel(
        IInternetProbeService internetProbeService,
        IOverlayStateStore overlayStateStore)
    {
        _internetProbeService = internetProbeService;
        _overlayStateStore = overlayStateStore;
        _overlayStateStore.SnapshotChanged += OnOverlayStateChanged;
    }

    public string WindowTitle => $"{WidgetTitle} Dashboard";

    public string WidgetTitle
    {
        get => _widgetTitle;
        private set
        {
            if (SetProperty(ref _widgetTitle, value))
            {
                OnPropertyChanged(nameof(WindowTitle));
            }
        }
    }

    public string Target
    {
        get => _target;
        private set => SetProperty(ref _target, value);
    }

    public string CurrentLatencyText
    {
        get => _currentLatencyText;
        private set => SetProperty(ref _currentLatencyText, value);
    }

    public string CurrentStatusText
    {
        get => _currentStatusText;
        private set => SetProperty(ref _currentStatusText, value);
    }

    public string LastMinuteAverageText
    {
        get => _lastMinuteAverageText;
        private set => SetProperty(ref _lastMinuteAverageText, value);
    }

    public string LastFifteenMinutesAverageText
    {
        get => _lastFifteenMinutesAverageText;
        private set => SetProperty(ref _lastFifteenMinutesAverageText, value);
    }

    public string LastHourAverageText
    {
        get => _lastHourAverageText;
        private set => SetProperty(ref _lastHourAverageText, value);
    }

    public string LifetimeAverageText
    {
        get => _lifetimeAverageText;
        private set => SetProperty(ref _lifetimeAverageText, value);
    }

    public string DroppedProbeCountText
    {
        get => _droppedProbeCountText;
        private set => SetProperty(ref _droppedProbeCountText, value);
    }

    public string DropPercentageText
    {
        get => _dropPercentageText;
        private set => SetProperty(ref _dropPercentageText, value);
    }

    public string ConsecutiveDropText
    {
        get => _consecutiveDropText;
        private set => SetProperty(ref _consecutiveDropText, value);
    }

    public string LastProbeText
    {
        get => _lastProbeText;
        private set => SetProperty(ref _lastProbeText, value);
    }

    public string LastSuccessfulProbeText
    {
        get => _lastSuccessfulProbeText;
        private set => SetProperty(ref _lastSuccessfulProbeText, value);
    }

    public void ShowFor(string probeKey, string widgetTitle)
    {
        _probeKey = probeKey;
        WidgetTitle = string.IsNullOrWhiteSpace(widgetTitle) ? "Internet Health" : widgetTitle;
        Refresh();
    }

    public void Dispose()
    {
        _overlayStateStore.SnapshotChanged -= OnOverlayStateChanged;
    }

    private void OnOverlayStateChanged(object? sender, OverlayStateSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(_probeKey))
        {
            return;
        }

        Dispatcher.UIThread.Post(Refresh);
    }

    private void Refresh()
    {
        if (string.IsNullOrWhiteSpace(_probeKey))
        {
            return;
        }

        var widget = _overlayStateStore.CurrentSnapshot.Widgets.FirstOrDefault(item => item.Id == _probeKey);
        if (widget is not null)
        {
            WidgetTitle = widget.Title;
        }

        var statistics = _internetProbeService.GetStatisticsSnapshot(_probeKey);
        Target = statistics.Target;
        CurrentLatencyText = FormatCurrentLatency(statistics);
        CurrentStatusText = FormatCurrentStatus(statistics, widget is not null);
        LastMinuteAverageText = FormatAverage(statistics.LastMinute);
        LastFifteenMinutesAverageText = FormatAverage(statistics.LastFifteenMinutes);
        LastHourAverageText = FormatAverage(statistics.LastHour);
        LifetimeAverageText = FormatAverage(statistics.Lifetime);
        DroppedProbeCountText = statistics.Lifetime.DroppedProbeCount.ToString(CultureInfo.CurrentCulture);
        DropPercentageText = string.Create(CultureInfo.CurrentCulture, $"{statistics.Lifetime.DropPercentage:0.0}%");
        ConsecutiveDropText = statistics.ConsecutiveFailureCount.ToString(CultureInfo.CurrentCulture);
        LastProbeText = FormatTimestamp(statistics.LastProbeAtUtc);
        LastSuccessfulProbeText = FormatTimestamp(statistics.LastSuccessfulProbeUtc);
    }

    private static string FormatCurrentLatency(InternetHealthStatisticsSnapshot statistics)
    {
        if (statistics.LastProbeAtUtc is null)
        {
            return "--";
        }

        if (statistics.IsOnline && statistics.CurrentLatencyMilliseconds is { } latency)
        {
            return $"{latency:0} ms";
        }

        return "Offline";
    }

    private static string FormatCurrentStatus(InternetHealthStatisticsSnapshot statistics, bool hasActiveWidget)
    {
        if (statistics.LastProbeAtUtc is null)
        {
            return hasActiveWidget
                ? "Waiting for first probe..."
                : "No active widget data available.";
        }

        if (statistics.IsOnline && statistics.LastMinute.AverageLatencyMilliseconds is { } avgMs)
        {
            return $"Avg {avgMs:0} ms over last minute";
        }

        return statistics.ConsecutiveFailureCount > 0
            ? $"{statistics.ConsecutiveFailureCount} consecutive dropped probes"
            : "Unavailable";
    }

    private static string FormatAverage(InternetHealthAggregate aggregate)
    {
        if (aggregate.ProbeCount == 0)
        {
            return "--";
        }

        if (aggregate.AverageLatencyMilliseconds is null)
        {
            return "No successful probes";
        }

        return $"{aggregate.AverageLatencyMilliseconds:0.0} ms";
    }

    private static string FormatTimestamp(DateTimeOffset? value)
    {
        return value?.LocalDateTime.ToString("g", CultureInfo.CurrentCulture) ?? "Never";
    }
}
