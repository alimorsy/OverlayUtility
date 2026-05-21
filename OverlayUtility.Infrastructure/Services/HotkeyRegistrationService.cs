using System.Collections.Concurrent;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Hotkeys;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Configuration;

namespace OverlayUtility.Infrastructure.Services;

public sealed class HotkeyRegistrationService : BackgroundService
{
    private static readonly TimeSpan DuplicateSuppressionWindow = TimeSpan.FromMilliseconds(100);

    private readonly IAppErrorReporter _errorReporter;
    private readonly IAudioOutputService _audioOutputService;
    private readonly IGlobalHotkeyService _globalHotkeyService;
    private readonly ILaunchActionService _launchActionService;
    private readonly ILogger<HotkeyRegistrationService> _logger;
    private readonly IOptionsMonitor<OverlayBackgroundOptions> _options;
    private readonly IOverlayWindowService _overlayWindowService;
    private readonly Dictionary<string, HotkeyBinding> _registeredBindings = new();
    private readonly ISettingsStore _settingsStore;
    private readonly object _syncRoot = new();
    private readonly TimeProvider _timeProvider;

    // Single-reader channel so hotkey presses never run in parallel. A bounded capacity of 1
    // with DropOldest means a burst (e.g. key-repeat from held keys) collapses to the most
    // recent press and does not pile up work on the thread pool.
    private readonly Channel<string> _pendingPresses = Channel.CreateBounded<string>(
        new BoundedChannelOptions(capacity: 4)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.DropOldest,
        });

    // ConcurrentDictionary because entries are added from the dispatch loop but removed from
    // the reconciliation loop. These run on different tasks, so we need lock-free coordination.
    // The reconciliation loop cleans entries up when their binding is unregistered, so the
    // dictionary no longer grows unbounded on binding churn.
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastDispatchByBindingId = new();

    public HotkeyRegistrationService(
        ISettingsStore settingsStore,
        IGlobalHotkeyService globalHotkeyService,
        IOverlayWindowService overlayWindowService,
        ILaunchActionService launchActionService,
        IAudioOutputService audioOutputService,
        IOptionsMonitor<OverlayBackgroundOptions> options,
        TimeProvider timeProvider,
        IAppErrorReporter errorReporter,
        ILogger<HotkeyRegistrationService> logger)
    {
        _settingsStore = settingsStore;
        _globalHotkeyService = globalHotkeyService;
        _overlayWindowService = overlayWindowService;
        _launchActionService = launchActionService;
        _audioOutputService = audioOutputService;
        _options = options;
        _timeProvider = timeProvider;
        _errorReporter = errorReporter;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_globalHotkeyService.IsSupported)
        {
            _logger.LogInformation("Global hotkeys are not supported on this platform/session.");
            return;
        }

        _globalHotkeyService.HotkeyPressed += OnHotkeyPressed;

        // Two concurrent async loops share the stopping token: the reconcile loop pulls
        // desired bindings from the settings store on an interval, and the dispatch loop
        // consumes hotkey-press events from the channel. Task.WhenAll makes the coordination
        // explicit — neither loop detaches onto the thread pool via Task.Run, and both
        // observe the same cancellation signal. When the stopping token fires, the dispatch
        // loop's ReadAllAsync throws OperationCanceledException, the reconcile loop's
        // Task.Delay does the same, and we drop into the shutdown cleanup path.
        try
        {
            await Task.WhenAll(
                ReconcileLoopAsync(stoppingToken),
                DispatchLoopAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Expected on graceful shutdown.
        }
        finally
        {
            _globalHotkeyService.HotkeyPressed -= OnHotkeyPressed;
            _pendingPresses.Writer.TryComplete();

            await UnregisterAllBindingsAsync();
        }
    }

    private async Task ReconcileLoopAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReconcileBindingsAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _errorReporter.Report(
                    source: "HotkeyRegistrationService",
                    operation: "Reconcile global hotkey bindings",
                    exception: ex,
                    severity: ErrorSeverity.Warning);
            }

            await Task.Delay(_options.CurrentValue.HotkeyReconcileInterval, stoppingToken);
        }
    }

    private async Task UnregisterAllBindingsAsync()
    {
        HotkeyBinding[] bindingsToUnregister;
        lock (_syncRoot)
        {
            bindingsToUnregister = _registeredBindings.Values.ToArray();
        }

        // Give the whole shutdown unregister loop a bounded budget so a slow or stuck
        // platform hotkey service can't hang graceful host shutdown indefinitely.
        using var shutdownBudget = new CancellationTokenSource(TimeSpan.FromSeconds(3));

        foreach (var binding in bindingsToUnregister)
        {
            try
            {
                await _globalHotkeyService.UnregisterAsync(binding.Id, shutdownBudget.Token);
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("Hotkey shutdown budget elapsed with {Count} bindings still registered.", bindingsToUnregister.Length);
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Ignoring hotkey unregistration failure for binding {BindingId} during shutdown.", binding.Id);
            }
        }
    }

    private void OnHotkeyPressed(string bindingId)
    {
        // Fast producer path — try to enqueue, dropping older entries if the reader is slow.
        _pendingPresses.Writer.TryWrite(bindingId);
    }

    private async Task DispatchLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var bindingId in _pendingPresses.Reader.ReadAllAsync(cancellationToken))
            {
                var now = _timeProvider.GetUtcNow();
                if (_lastDispatchByBindingId.TryGetValue(bindingId, out var lastDispatch)
                    && now - lastDispatch < DuplicateSuppressionWindow)
                {
                    continue;
                }

                _lastDispatchByBindingId[bindingId] = now;
                await HandleHotkeyPressedAsync(bindingId);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task HandleHotkeyPressedAsync(string bindingId)
    {
        HotkeyBinding? binding;
        lock (_syncRoot)
        {
            _registeredBindings.TryGetValue(bindingId, out binding);
        }

        if (binding is null)
        {
            return;
        }

        try
        {
            switch (binding.CommandKind)
            {
                case HotkeyCommandKind.ToggleOverlay:
                    _overlayWindowService.ToggleOverlayVisibility();
                    break;
                case HotkeyCommandKind.ToggleMute:
                    await _audioOutputService.ToggleMuteAsync(CancellationToken.None);
                    break;
                case HotkeyCommandKind.LaunchAction when !string.IsNullOrWhiteSpace(binding.ActionId):
                    await _launchActionService.ExecuteAsync(binding.ActionId, CancellationToken.None);
                    break;
            }
        }
        catch (Exception ex)
        {
            _errorReporter.Report(
                source: "HotkeyRegistrationService",
                operation: $"Handle hotkey press for binding '{binding.Gesture}'",
                exception: ex,
                severity: ErrorSeverity.Warning);
        }
    }

    private async Task ReconcileBindingsAsync(CancellationToken cancellationToken)
    {
        var desiredBindings = (await _settingsStore.GetHotkeyBindingsAsync(cancellationToken))
            .Where(binding => binding.Enabled)
            .ToDictionary(binding => binding.Id, binding => binding);

        string[] removedBindingIds;
        lock (_syncRoot)
        {
            removedBindingIds = _registeredBindings.Keys.Except(desiredBindings.Keys).ToArray();
        }

        foreach (var removedBindingId in removedBindingIds)
        {
            await _globalHotkeyService.UnregisterAsync(removedBindingId, cancellationToken);
            lock (_syncRoot)
            {
                _registeredBindings.Remove(removedBindingId);
            }

            // Drop the dedup suppression entry so a future binding with the same ID does not
            // inherit a stale "last fired" timestamp that silently swallows its first press.
            _lastDispatchByBindingId.TryRemove(removedBindingId, out _);
        }

        var claimedGestures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var binding in desiredBindings.Values.OrderBy(item => item.Gesture).ThenBy(item => item.Id))
        {
            HotkeyBinding? registeredBinding;
            lock (_syncRoot)
            {
                _registeredBindings.TryGetValue(binding.Id, out registeredBinding);
            }

            if (registeredBinding == binding)
            {
                continue;
            }

            var normalizedGesture = HotkeyGestureNormalizer.Normalize(binding.Gesture);
            if (!claimedGestures.Add(normalizedGesture))
            {
                _logger.LogWarning(
                    "Skipping hotkey binding {BindingId} because gesture '{Gesture}' is duplicated by another enabled binding.",
                    binding.Id,
                    binding.Gesture);

                await _globalHotkeyService.UnregisterAsync(binding.Id, cancellationToken);
                lock (_syncRoot)
                {
                    _registeredBindings.Remove(binding.Id);
                }

                continue;
            }

            try
            {
                await _globalHotkeyService.RegisterAsync(binding, cancellationToken);
                lock (_syncRoot)
                {
                    _registeredBindings[binding.Id] = binding;
                }
            }
            catch (Exception ex)
            {
                _errorReporter.Report(
                    source: "HotkeyRegistrationService",
                    operation: $"Register hotkey binding '{binding.Gesture}'",
                    exception: ex,
                    severity: ErrorSeverity.Warning);

                lock (_syncRoot)
                {
                    _registeredBindings.Remove(binding.Id);
                }
            }
        }
    }
}
