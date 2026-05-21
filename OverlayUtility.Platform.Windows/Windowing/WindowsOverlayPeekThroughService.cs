using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Platform.Windows.Windowing;

[SupportedOSPlatform("windows")]
public sealed class WindowsOverlayPeekThroughService : IOverlayPeekThroughService
{
    private const int CircleRadiusPixels = 120;
    private const int RegionDifferenceMode = 4;
    private const int VirtualKeyControl = 0x11;

    private readonly object _syncRoot = new();
    private AppliedRegionState? _appliedState;

    public bool IsSupported => true;

    public void Update(OverlayPeekTarget target)
    {
        if (target.NativeHandle is not IntPtr nativeWindowHandle
            || nativeWindowHandle == IntPtr.Zero
            || !target.IsVisible
            || target.Frame.Width <= 0
            || target.Frame.Height <= 0)
        {
            Reset();
            return;
        }

        if (!IsControlPressed() || !TryGetCursorPosition(out var cursorPosition) || !target.Frame.Contains(cursorPosition))
        {
            Reset();
            return;
        }

        var localCenter = new OverlayPoint(
            cursorPosition.X - target.Frame.X,
            cursorPosition.Y - target.Frame.Y);
        var nextState = new AppliedRegionState(nativeWindowHandle, target.Frame, localCenter);

        lock (_syncRoot)
        {
            if (_appliedState == nextState)
            {
                return;
            }

            ApplyCircularHole(nativeWindowHandle, target.Frame, localCenter);
            _appliedState = nextState;
        }
    }

    public void Reset()
    {
        lock (_syncRoot)
        {
            if (_appliedState is null)
            {
                return;
            }

            // Passing IntPtr.Zero tells Windows to release any previously-set region.
            _ = SetWindowRgn(_appliedState.WindowHandle, IntPtr.Zero, true);
            _appliedState = null;
        }
    }

    public void Dispose()
    {
        Reset();
    }

    private static void ApplyCircularHole(
        IntPtr nativeWindowHandle,
        OverlayWindowFrame windowFrame,
        OverlayPoint localCenter)
    {
        var windowRegion = CreateRectRgn(0, 0, windowFrame.Width, windowFrame.Height);
        if (windowRegion == IntPtr.Zero)
        {
            return;
        }

        var holeRegion = CreateEllipticRgn(
            localCenter.X - CircleRadiusPixels,
            localCenter.Y - CircleRadiusPixels,
            localCenter.X + CircleRadiusPixels,
            localCenter.Y + CircleRadiusPixels);

        if (holeRegion == IntPtr.Zero)
        {
            DeleteObject(windowRegion);
            return;
        }

        // CombineRgn returns the region complexity (NULLREGION/SIMPLEREGION/COMPLEXREGION) or ERROR.
        // We don't act on the result — if the combine fails, SetWindowRgn below will either succeed with
        // an uninteresting region or fail and we'll fall into the cleanup path. Assigning to discard
        // keeps the Win32 return value explicit for future readers.
        _ = CombineRgn(windowRegion, windowRegion, holeRegion, RegionDifferenceMode);
        _ = DeleteObject(holeRegion);

        // SetWindowRgn takes ownership of windowRegion on success (Windows will delete it when the
        // window is destroyed or a new region replaces it). On failure, we still own the handle and
        // must free it here to avoid a GDI leak.
        if (!SetWindowRgn(nativeWindowHandle, windowRegion, true))
        {
            _ = DeleteObject(windowRegion);
        }
    }

    private static bool IsControlPressed()
    {
        return GetAsyncKeyState(VirtualKeyControl) < 0;
    }

    private static bool TryGetCursorPosition(out OverlayPoint screenPoint)
    {
        if (!GetCursorPos(out var cursorPoint))
        {
            screenPoint = new OverlayPoint(0, 0);
            return false;
        }

        screenPoint = new OverlayPoint(cursorPoint.X, cursorPoint.Y);
        return true;
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateEllipticRgn(int left, int top, int right, int bottom);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern int CombineRgn(IntPtr destinationRegion, IntPtr sourceRegion1, IntPtr sourceRegion2, int combineMode);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteObject(IntPtr handle);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowRgn(IntPtr windowHandle, IntPtr regionHandle, bool redraw);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetCursorPos(out NativePoint point);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    private sealed record AppliedRegionState(
        IntPtr WindowHandle,
        OverlayWindowFrame WindowFrame,
        OverlayPoint LocalCenter);
}
