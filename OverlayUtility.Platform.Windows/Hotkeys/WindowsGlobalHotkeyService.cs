using OverlayUtility.Core.Hotkeys;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace OverlayUtility.Platform.Windows.Hotkeys;

[SupportedOSPlatform("windows")]
public sealed class WindowsGlobalHotkeyService : IGlobalHotkeyService, IDisposable
{
    private const int WmApp = 0x8000;
    private const int WmClose = 0x0010;
    private const int WmHotkey = 0x0312;
    private const int WmExecuteQueuedAction = WmApp + 1;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private static readonly IntPtr MessageOnlyWindow = new(-3);

    private readonly Dictionary<string, int> _bindingToHotkeyId = new();
    private readonly Dictionary<int, string> _hotkeyIdToBinding = new();
    private readonly ConcurrentQueue<QueuedWindowAction> _pendingWindowActions = new();
    private readonly AutoResetEvent _windowReady = new(false);
    private readonly object _syncRoot = new();
    private readonly Thread _windowThread;
    private readonly WndProc _windowProcDelegate;
    private Exception? _windowStartupException;
    private IntPtr _windowHandle;
    private ushort _windowClassAtom;
    private int _nextHotkeyId = 1;
    private bool _isDisposed;

    public WindowsGlobalHotkeyService()
    {
        _windowProcDelegate = WindowProc;
        _windowThread = new Thread(MessageLoop)
        {
            IsBackground = true,
            Name = "OverlayUtility.GlobalHotkeys",
        };
        _windowThread.SetApartmentState(ApartmentState.STA);
        _windowThread.Start();
        _windowReady.WaitOne();
    }

    public bool IsSupported => true;

    public event Action<string>? HotkeyPressed;

    public Task RegisterAsync(HotkeyBinding binding, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var parsedGesture = ParseGesture(binding.Gesture);
        return InvokeOnWindowThreadAsync(
            () =>
            {
                lock (_syncRoot)
                {
                    if (_bindingToHotkeyId.TryGetValue(binding.Id, out var existingHotkeyId))
                    {
                        UnregisterHotKey(_windowHandle, existingHotkeyId);
                        _bindingToHotkeyId.Remove(binding.Id);
                        _hotkeyIdToBinding.Remove(existingHotkeyId);
                    }

                    var hotkeyId = _nextHotkeyId++;
                    if (!RegisterHotKey(_windowHandle, hotkeyId, parsedGesture.Modifiers, parsedGesture.VirtualKey))
                    {
                        var errorCode = Marshal.GetLastWin32Error();
                        throw CreateRegistrationException(binding.Gesture, errorCode);
                    }

                    _bindingToHotkeyId[binding.Id] = hotkeyId;
                    _hotkeyIdToBinding[hotkeyId] = binding.Id;
                }
            },
            cancellationToken);
    }

    public Task UnregisterAsync(string bindingId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return InvokeOnWindowThreadAsync(
            () =>
            {
                lock (_syncRoot)
                {
                    if (!_bindingToHotkeyId.TryGetValue(bindingId, out var hotkeyId))
                    {
                        return;
                    }

                    UnregisterHotKey(_windowHandle, hotkeyId);
                    _bindingToHotkeyId.Remove(bindingId);
                    _hotkeyIdToBinding.Remove(hotkeyId);
                }
            },
            cancellationToken);
    }

    public void Dispose()
    {
        // Idempotent: a second Dispose call must not re-post WM_CLOSE to an already-destroyed
        // window handle and must not race with the thread join below.
        if (_isDisposed)
        {
            return;
        }
        _isDisposed = true;

        if (_windowHandle != IntPtr.Zero)
        {
            // Fail any actions still sitting in the queue so callers observing their Task
            // don't hang forever after the message loop exits.
            while (_pendingWindowActions.TryDequeue(out var queued))
            {
                queued.CompletionSource.TrySetException(new ObjectDisposedException(nameof(WindowsGlobalHotkeyService)));
            }

            PostMessage(_windowHandle, WmClose, IntPtr.Zero, IntPtr.Zero);
        }

        // Wait for the message loop thread to exit so the window class and region handles
        // are released before Dispose returns. Bounded to 2s so a stuck thread can't hang
        // host shutdown indefinitely.
        if (_windowThread.IsAlive)
        {
            _windowThread.Join(TimeSpan.FromSeconds(2));
        }

        _windowReady.Dispose();
    }

    private void MessageLoop()
    {
        var className = $"OverlayUtilityHotkeys_{Guid.NewGuid():N}";
        var wndClass = new WndClass
        {
            LpfnWndProc = Marshal.GetFunctionPointerForDelegate(_windowProcDelegate),
            HInstance = GetModuleHandle(null),
            LpszClassName = className,
        };

        try
        {
            _windowClassAtom = RegisterClass(ref wndClass);
            if (_windowClassAtom == 0)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to register the hotkey message window class.");
            }

            _windowHandle = CreateWindowEx(
                0,
                className,
                string.Empty,
                0,
                0,
                0,
                0,
                0,
                MessageOnlyWindow,
                IntPtr.Zero,
                wndClass.HInstance,
                IntPtr.Zero);

            if (_windowHandle == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to create the hotkey message window.");
            }
        }
        catch (Exception ex)
        {
            _windowStartupException = ex;
        }
        finally
        {
            _windowReady.Set();
        }

        if (_windowStartupException is not null)
        {
            return;
        }

        while (GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref message);
            DispatchMessage(ref message);
        }

        if (_windowHandle != IntPtr.Zero)
        {
            DestroyWindow(_windowHandle);
            _windowHandle = IntPtr.Zero;
        }

        if (_windowClassAtom != 0)
        {
            UnregisterClass(className, wndClass.HInstance);
            _windowClassAtom = 0;
        }
    }

    private IntPtr WindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam)
    {
        if (message == WmExecuteQueuedAction)
        {
            DrainQueuedWindowActions();
            return IntPtr.Zero;
        }

        if (message == WmHotkey)
        {
            string? bindingId;
            lock (_syncRoot)
            {
                _hotkeyIdToBinding.TryGetValue(wParam.ToInt32(), out bindingId);
            }

            if (bindingId is not null)
            {
                HotkeyPressed?.Invoke(bindingId);
            }

            return IntPtr.Zero;
        }

        if (message == WmClose)
        {
            PostQuitMessage(0);
            return IntPtr.Zero;
        }

        return DefWindowProc(hwnd, message, wParam, lParam);
    }

    private void EnsureWindowReady()
    {
        if (_windowStartupException is not null)
        {
            throw new InvalidOperationException("Global hotkey window is not available.", _windowStartupException);
        }

        if (_isDisposed)
        {
            throw new ObjectDisposedException(nameof(WindowsGlobalHotkeyService));
        }

        if (_windowHandle == IntPtr.Zero)
        {
            throw new InvalidOperationException("Global hotkey window is not available.");
        }
    }

    private Task InvokeOnWindowThreadAsync(Action action, CancellationToken cancellationToken)
    {
        EnsureWindowReady();

        var completionSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingWindowActions.Enqueue(new QueuedWindowAction(action, completionSource, cancellationToken));

        if (!PostMessage(_windowHandle, WmExecuteQueuedAction, IntPtr.Zero, IntPtr.Zero))
        {
            var errorCode = Marshal.GetLastWin32Error();
            completionSource.TrySetException(
                new InvalidOperationException(
                    $"Failed to queue a hotkey window operation (Win32 {errorCode}: {new Win32Exception(errorCode).Message})."));
        }

        return completionSource.Task;
    }

    private void DrainQueuedWindowActions()
    {
        while (_pendingWindowActions.TryDequeue(out var queuedAction))
        {
            if (queuedAction.CancellationToken.IsCancellationRequested)
            {
                queuedAction.CompletionSource.TrySetCanceled(queuedAction.CancellationToken);
                continue;
            }

            try
            {
                queuedAction.Action();
                queuedAction.CompletionSource.TrySetResult();
            }
            catch (Exception ex)
            {
                queuedAction.CompletionSource.TrySetException(ex);
            }
        }
    }

    // Win32 ERROR_HOTKEY_ALREADY_REGISTERED — returned by RegisterHotKey when the
    // specified modifier+key combination is already claimed by this or another process.
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    private static InvalidOperationException CreateRegistrationException(string gesture, int errorCode)
    {
        var reason = new Win32Exception(errorCode).Message;
        var message = errorCode == ErrorHotkeyAlreadyRegistered
            ? $"Global hotkey '{gesture}' is already registered by this or another application."
            : $"Failed to register global hotkey '{gesture}' (Win32 {errorCode}: {reason}).";

        return new InvalidOperationException(message);
    }

    private static ParsedGesture ParseGesture(string gesture)
    {
        var normalizedGesture = HotkeyGestureNormalizer.Normalize(gesture);
        var tokens = normalizedGesture.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length < 2)
        {
            throw new InvalidOperationException($"Invalid hotkey gesture '{gesture}'.");
        }

        uint modifiers = 0;
        for (var index = 0; index < tokens.Length - 1; index++)
        {
            modifiers |= tokens[index].ToUpperInvariant() switch
            {
                "CTRL" or "CONTROL" => ModControl,
                "ALT" => ModAlt,
                "SHIFT" => ModShift,
                "WIN" or "WINDOWS" => ModWin,
                _ => throw new InvalidOperationException($"Unsupported modifier '{tokens[index]}'."),
            };
        }

        var virtualKey = ParseVirtualKey(tokens[^1]);
        return new ParsedGesture(modifiers, virtualKey);
    }

    private static uint ParseVirtualKey(string keyToken)
    {
        if (keyToken.Length == 1)
        {
            return char.ToUpperInvariant(keyToken[0]);
        }

        if (keyToken.StartsWith("F", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(keyToken[1..], out var functionKey)
            && functionKey is >= 1 and <= 24)
        {
            return (uint)(0x70 + functionKey - 1);
        }

        return keyToken.ToUpperInvariant() switch
        {
            "SPACE" => 0x20,
            "TAB" => 0x09,
            "ESC" or "ESCAPE" => 0x1B,
            "ENTER" => 0x0D,
            "UP" => 0x26,
            "DOWN" => 0x28,
            "LEFT" => 0x25,
            "RIGHT" => 0x27,
            _ => throw new InvalidOperationException($"Unsupported hotkey key '{keyToken}'."),
        };
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClass(ref WndClass lpWndClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool UnregisterClass(string lpClassName, IntPtr hInstance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        int exStyle,
        string lpClassName,
        string lpWindowName,
        int dwStyle,
        int x,
        int y,
        int nWidth,
        int nHeight,
        IntPtr hWndParent,
        IntPtr hMenu,
        IntPtr hInstance,
        IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern sbyte GetMessage(out Msg lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref Msg lpmsg);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int nExitCode);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClass
    {
        public uint Style;
        public IntPtr LpfnWndProc;
        public int CbClsExtra;
        public int CbWndExtra;
        public IntPtr HInstance;
        public IntPtr HIcon;
        public IntPtr HCursor;
        public IntPtr HbrBackground;
        public string? LpszMenuName;
        public string LpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public IntPtr Hwnd;
        public uint Message;
        public IntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int PtX;
        public int PtY;
    }

    private sealed record ParsedGesture(uint Modifiers, uint VirtualKey);

    private sealed record QueuedWindowAction(
        Action Action,
        TaskCompletionSource CompletionSource,
        CancellationToken CancellationToken);

    private delegate IntPtr WndProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
}
