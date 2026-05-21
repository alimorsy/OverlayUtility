using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OverlayUtility.Core.Models;

namespace OverlayUtility.App.ViewModels;

public sealed partial class WidgetConfigurationEditorViewModel : ObservableObject
{
    private readonly Func<WidgetConfigurationEditorViewModel, Task> _deleteAsync;
    private readonly Func<WidgetConfigurationEditorViewModel, Task> _saveAsync;
    private readonly Func<WidgetConfigurationEditorViewModel, Task> _moveUpAsync;
    private readonly Func<WidgetConfigurationEditorViewModel, Task> _moveDownAsync;
    private bool _canMoveUp;
    private bool _canMoveDown;

    public WidgetConfigurationEditorViewModel(
        WidgetConfiguration configuration,
        Func<WidgetConfigurationEditorViewModel, Task> saveAsync,
        Func<WidgetConfigurationEditorViewModel, Task> deleteAsync,
        Func<WidgetConfigurationEditorViewModel, Task> moveUpAsync,
        Func<WidgetConfigurationEditorViewModel, Task> moveDownAsync)
    {
        _saveAsync = saveAsync;
        _deleteAsync = deleteAsync;
        _moveUpAsync = moveUpAsync;
        _moveDownAsync = moveDownAsync;

        Id = configuration.Id;
        Kind = configuration.Kind;
        DisplayName = configuration.DisplayName;
        // Flatten the typed payload into the string fields that the existing editor XAML
        // continues to bind against. ToModel rebuilds the typed payload on save.
        var (flatSymbol, flatProvider) = FlattenPayload(configuration.Payload);
        SymbolOrTarget = flatSymbol;
        ProviderKey = flatProvider;
        PollIntervalSeconds = configuration.PollIntervalSeconds.ToString(CultureInfo.InvariantCulture);
        Enabled = configuration.Enabled;

        SaveCommand = new AsyncRelayCommand(() => _saveAsync(this));
        DeleteCommand = new AsyncRelayCommand(() => _deleteAsync(this));
        MoveUpCommand = new AsyncRelayCommand(
            execute: () => _moveUpAsync(this),
            canExecute: () => CanMoveUp);
        MoveDownCommand = new AsyncRelayCommand(
            execute: () => _moveDownAsync(this),
            canExecute: () => CanMoveDown);
    }

    public bool CanMoveUp
    {
        get => _canMoveUp;
        set
        {
            if (SetProperty(ref _canMoveUp, value))
            {
                MoveUpCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool CanMoveDown
    {
        get => _canMoveDown;
        set
        {
            if (SetProperty(ref _canMoveDown, value))
            {
                MoveDownCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string KindLabel => Kind switch
    {
        OverlayWidgetKind.Clock => "Clock",
        OverlayWidgetKind.CpuUsage => "CPU",
        OverlayWidgetKind.MemoryUsage => "Memory",
        OverlayWidgetKind.SystemHealth => "System",
        OverlayWidgetKind.InternetHealth => "Internet",
        OverlayWidgetKind.FxRate => "FX rate",
        OverlayWidgetKind.GoldRate => "Gold",
        OverlayWidgetKind.StockPrice => "Stock",
        OverlayWidgetKind.CryptoPrice => "Crypto",
        OverlayWidgetKind.LaunchAction => "Action",
        OverlayWidgetKind.AiChat => "AI chat",
        _ => Kind.ToString(),
    };

    public bool HasSymbolField => Kind is OverlayWidgetKind.InternetHealth
        or OverlayWidgetKind.FxRate
        or OverlayWidgetKind.GoldRate
        or OverlayWidgetKind.StockPrice
        or OverlayWidgetKind.CryptoPrice
        or OverlayWidgetKind.LaunchAction;

    public bool HasProviderField => Kind is OverlayWidgetKind.FxRate
        or OverlayWidgetKind.GoldRate
        or OverlayWidgetKind.StockPrice
        or OverlayWidgetKind.CryptoPrice;

    public string SymbolFieldLabel => Kind switch
    {
        OverlayWidgetKind.InternetHealth => "Probe target",
        OverlayWidgetKind.LaunchAction => "Action id",
        _ => "Symbol",
    };

    public string SymbolFieldWatermark => Kind switch
    {
        OverlayWidgetKind.InternetHealth => "https://example.com",
        OverlayWidgetKind.LaunchAction => "action-id",
        OverlayWidgetKind.FxRate => "USD:EGP",
        OverlayWidgetKind.GoldRate => "XAU:EGP",
        OverlayWidgetKind.StockPrice => "aapl.us",
        OverlayWidgetKind.CryptoPrice => "bitcoin:usd",
        _ => string.Empty,
    };

    private static (string Symbol, string Provider) FlattenPayload(WidgetPayload payload)
    {
        return payload switch
        {
            InternetWidgetPayload internetPayload => (internetPayload.Target, string.Empty),
            MarketWidgetPayload marketPayload => (marketPayload.Symbol, marketPayload.ProviderKey ?? string.Empty),
            LaunchActionWidgetPayload launchPayload => (launchPayload.ActionId, string.Empty),
            _ => (string.Empty, string.Empty),
        };
    }

    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    private OverlayWidgetKind _kind;

    [ObservableProperty]
    private string _pollIntervalSeconds = "30";

    [ObservableProperty]
    private string _providerKey = string.Empty;

    [ObservableProperty]
    private string _symbolOrTarget = string.Empty;

    public string Id { get; }

    public IAsyncRelayCommand SaveCommand { get; }

    public IAsyncRelayCommand DeleteCommand { get; }

    public IAsyncRelayCommand MoveUpCommand { get; }

    public IAsyncRelayCommand MoveDownCommand { get; }

    public WidgetConfiguration ToModel(int sortOrder)
    {
        if (!int.TryParse(PollIntervalSeconds, out var interval) || interval <= 0)
        {
            throw new InvalidOperationException("Poll interval must be a positive integer.");
        }

        return new WidgetConfiguration(
            Id: Id,
            Kind: Kind,
            DisplayName: DisplayName.Trim(),
            Payload: BuildPayload(),
            Enabled: Enabled,
            PollIntervalSeconds: interval,
            SortOrder: sortOrder);
    }

    private WidgetPayload BuildPayload()
    {
        var symbol = SymbolOrTarget?.Trim() ?? string.Empty;
        var provider = SettingsEditorValueParser.NullIfWhiteSpace(ProviderKey);

        return Kind switch
        {
            OverlayWidgetKind.InternetHealth => new InternetWidgetPayload(symbol),
            OverlayWidgetKind.LaunchAction => new LaunchActionWidgetPayload(symbol),
            OverlayWidgetKind.FxRate or OverlayWidgetKind.GoldRate or OverlayWidgetKind.CryptoPrice
                or OverlayWidgetKind.StockPrice => new MarketWidgetPayload(
                    Symbol: symbol,
                    QuoteCurrency: InferQuoteCurrencyFromSymbol(Kind, symbol),
                    ProviderKey: provider),
            _ => WidgetPayload.None,
        };
    }

    private static string InferQuoteCurrencyFromSymbol(OverlayWidgetKind kind, string symbol)
    {
        var parts = symbol.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return kind switch
        {
            OverlayWidgetKind.FxRate when parts.Length == 2 => parts[1],
            OverlayWidgetKind.GoldRate when parts.Length == 2 => parts[1],
            OverlayWidgetKind.CryptoPrice when parts.Length == 2 => parts[1],
            OverlayWidgetKind.StockPrice => "USD",
            _ => "USD",
        };
    }
}

public sealed partial class LaunchActionEditorViewModel : ObservableObject
{
    private readonly Func<LaunchActionEditorViewModel, Task> _deleteAsync;
    private readonly Func<LaunchActionEditorViewModel, Task> _runAsync;
    private readonly Func<LaunchActionEditorViewModel, Task> _saveAsync;

    public LaunchActionEditorViewModel(
        LaunchAction action,
        Func<LaunchActionEditorViewModel, Task> saveAsync,
        Func<LaunchActionEditorViewModel, Task> deleteAsync,
        Func<LaunchActionEditorViewModel, Task> runAsync)
    {
        _saveAsync = saveAsync;
        _deleteAsync = deleteAsync;
        _runAsync = runAsync;

        Id = action.Id;
        Label = action.Label;
        ActionTypeText = action.ActionType.ToString();
        Target = action.Target;
        Arguments = action.Arguments ?? string.Empty;
        Enabled = action.Enabled;
        IconPath = action.IconPath ?? string.Empty;

        SaveCommand = new AsyncRelayCommand(() => _saveAsync(this));
        DeleteCommand = new AsyncRelayCommand(() => _deleteAsync(this));
        RunCommand = new AsyncRelayCommand(() => _runAsync(this));
    }

    [ObservableProperty]
    private string _actionTypeText = LaunchActionType.Url.ToString();

    [ObservableProperty]
    private string _arguments = string.Empty;

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    private string _iconPath = string.Empty;

    [ObservableProperty]
    private string _label = string.Empty;

    [ObservableProperty]
    private string _target = string.Empty;

    public string Id { get; }

    public IAsyncRelayCommand SaveCommand { get; }

    public IAsyncRelayCommand DeleteCommand { get; }

    public IAsyncRelayCommand RunCommand { get; }

    public LaunchAction ToModel()
    {
        if (!Enum.TryParse<LaunchActionType>(ActionTypeText, true, out var actionType))
        {
            throw new InvalidOperationException("Invalid action type.");
        }

        return new LaunchAction(
            Id: Id,
            Label: Label.Trim(),
            ActionType: actionType,
            Target: Target.Trim(),
            Arguments: SettingsEditorValueParser.NullIfWhiteSpace(Arguments),
            Enabled: Enabled,
            IconPath: SettingsEditorValueParser.NullIfWhiteSpace(IconPath));
    }
}

public sealed partial class ReminderEditorViewModel : ObservableObject
{
    private readonly Func<ReminderEditorViewModel, Task> _deleteAsync;
    private readonly Func<ReminderEditorViewModel, Task> _saveAsync;

    public ReminderEditorViewModel(
        Reminder reminder,
        Func<ReminderEditorViewModel, Task> saveAsync,
        Func<ReminderEditorViewModel, Task> deleteAsync)
    {
        _saveAsync = saveAsync;
        _deleteAsync = deleteAsync;

        Id = reminder.Id;
        Title = reminder.Title;
        Message = reminder.Message;
        DueAtText = reminder.DueAtUtc.LocalDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        RecurrenceText = reminder.Recurrence.ToString();
        Enabled = reminder.Enabled;
        LastFiredText = reminder.LastFiredAtUtc?.LocalDateTime.ToString("g", CultureInfo.CurrentCulture) ?? "Never";

        SaveCommand = new AsyncRelayCommand(() => _saveAsync(this));
        DeleteCommand = new AsyncRelayCommand(() => _deleteAsync(this));
    }

    [ObservableProperty]
    private string _dueAtText = string.Empty;

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    private string _lastFiredText = "Never";

    [ObservableProperty]
    private string _message = string.Empty;

    [ObservableProperty]
    private string _recurrenceText = ReminderRecurrence.OneTime.ToString();

    [ObservableProperty]
    private string _title = string.Empty;

    public string Id { get; }

    public IAsyncRelayCommand SaveCommand { get; }

    public IAsyncRelayCommand DeleteCommand { get; }

    public Reminder ToModel()
    {
        if (!DateTimeOffset.TryParse(DueAtText, out var dueAt))
        {
            throw new InvalidOperationException("Due time must be a valid date/time.");
        }

        if (!Enum.TryParse<ReminderRecurrence>(RecurrenceText, true, out var recurrence))
        {
            throw new InvalidOperationException("Invalid recurrence.");
        }

        return new Reminder(
            Id: Id,
            Title: Title.Trim(),
            Message: Message.Trim(),
            DueAtUtc: dueAt.ToUniversalTime(),
            Recurrence: recurrence,
            Enabled: Enabled,
            LastFiredAtUtc: null);
    }
}

public sealed partial class TopicWatcherEditorViewModel : ObservableObject
{
    private readonly Func<TopicWatcherEditorViewModel, Task> _deleteAsync;
    private readonly Func<TopicWatcherEditorViewModel, Task> _saveAsync;

    public TopicWatcherEditorViewModel(
        TopicWatcher watcher,
        Func<TopicWatcherEditorViewModel, Task> saveAsync,
        Func<TopicWatcherEditorViewModel, Task> deleteAsync)
    {
        _saveAsync = saveAsync;
        _deleteAsync = deleteAsync;

        Id = watcher.Id;
        Name = watcher.Name;
        Query = watcher.Query;
        ProviderTypeText = watcher.ProviderType.ToString();
        FrequencyHours = watcher.FrequencyHours.ToString(CultureInfo.InvariantCulture);
        Enabled = watcher.Enabled;
        LastRunText = watcher.LastRunUtc?.LocalDateTime.ToString("g", CultureInfo.CurrentCulture) ?? "Never";
        LastSuccessText = watcher.LastSuccessUtc?.LocalDateTime.ToString("g", CultureInfo.CurrentCulture) ?? "Never";

        SaveCommand = new AsyncRelayCommand(() => _saveAsync(this));
        DeleteCommand = new AsyncRelayCommand(() => _deleteAsync(this));
    }

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    private string _frequencyHours = "12";

    [ObservableProperty]
    private string _lastRunText = "Never";

    [ObservableProperty]
    private string _lastSuccessText = "Never";

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _providerTypeText = TopicWatcherProviderType.HackerNews.ToString();

    [ObservableProperty]
    private string _query = string.Empty;

    public string Id { get; }

    public IAsyncRelayCommand SaveCommand { get; }

    public IAsyncRelayCommand DeleteCommand { get; }

    public TopicWatcher ToModel()
    {
        if (!Enum.TryParse<TopicWatcherProviderType>(ProviderTypeText, true, out var providerType))
        {
            throw new InvalidOperationException("Invalid topic watcher provider.");
        }

        if (!int.TryParse(FrequencyHours, out var frequencyHours) || frequencyHours <= 0)
        {
            throw new InvalidOperationException("Frequency must be a positive integer.");
        }

        return new TopicWatcher(
            Id: Id,
            Name: Name.Trim(),
            Query: Query.Trim(),
            ProviderType: providerType,
            Enabled: Enabled,
            FrequencyHours: frequencyHours,
            LastRunUtc: null,
            LastSuccessUtc: null);
    }
}

public sealed partial class HotkeyBindingEditorViewModel : ObservableObject
{
    private readonly Func<HotkeyBindingEditorViewModel, Task> _deleteAsync;
    private readonly Func<HotkeyBindingEditorViewModel, Task> _saveAsync;

    public HotkeyBindingEditorViewModel(
        HotkeyBinding binding,
        Func<HotkeyBindingEditorViewModel, Task> saveAsync,
        Func<HotkeyBindingEditorViewModel, Task> deleteAsync)
    {
        _saveAsync = saveAsync;
        _deleteAsync = deleteAsync;

        Id = binding.Id;
        CommandKindText = binding.CommandKind.ToString();
        Gesture = binding.Gesture;
        ActionId = binding.ActionId ?? string.Empty;
        Enabled = binding.Enabled;

        SaveCommand = new AsyncRelayCommand(() => _saveAsync(this));
        DeleteCommand = new AsyncRelayCommand(() => _deleteAsync(this));
    }

    [ObservableProperty]
    private string _actionId = string.Empty;

    [ObservableProperty]
    private string _commandKindText = HotkeyCommandKind.ToggleOverlay.ToString();

    [ObservableProperty]
    private bool _enabled;

    [ObservableProperty]
    private string _gesture = string.Empty;

    public string Id { get; }

    public IAsyncRelayCommand SaveCommand { get; }

    public IAsyncRelayCommand DeleteCommand { get; }

    public HotkeyBinding ToModel()
    {
        if (!Enum.TryParse<HotkeyCommandKind>(CommandKindText, true, out var commandKind))
        {
            throw new InvalidOperationException("Invalid hotkey command kind.");
        }

        return new HotkeyBinding(
            Id: Id,
            CommandKind: commandKind,
            Gesture: Gesture.Trim(),
            ActionId: SettingsEditorValueParser.NullIfWhiteSpace(ActionId),
            Enabled: Enabled);
    }
}

internal static class SettingsEditorValueParser
{
    public static string? NullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
