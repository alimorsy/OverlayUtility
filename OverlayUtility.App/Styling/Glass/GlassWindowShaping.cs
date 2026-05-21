using System;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Controls;

namespace OverlayUtility.App.Styling.Glass;

/// <summary>
/// Clips a <see cref="Window"/> to a rounded rectangle via the Win32
/// <c>SetWindowRgn</c> API. This is required on Windows because Avalonia's
/// <c>Visual.Clip</c> property only clips the managed visual tree — it does
/// not reach the DWM compositor layer that renders
/// <see cref="Avalonia.Controls.WindowTransparencyLevel.AcrylicBlur"/>.
///
/// Without a native window region, the DWM acrylic layer is painted across
/// the entire rectangular client area of the window, ignoring whatever
/// rounded geometry the template draws inside. Pixels outside the rounded
/// shell shape then render as blurred-and-tinted desktop instead of true
/// transparent passthrough — the "opaque square corners beyond the rounded
/// edge" symptom. Setting a rounded window region via <c>SetWindowRgn</c>
/// tells the OS that the window's shape is a rounded rectangle; DWM then
/// composes the acrylic only inside the region, and pixels outside the
/// region are not part of the window at all, so they pass straight through
/// to the desktop.
///
/// The region is rebuilt on <see cref="Control.SizeChanged"/> and
/// <see cref="Window.Opened"/> so it always matches the current window
/// bounds. Native handle and DPI are read fresh on every update.
///
/// On non-Windows platforms this is a no-op because there is no DWM to clip.
/// </summary>
public static class GlassWindowShaping
{
    public static void AttachRoundedRegion(Window window, double cornerRadius)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        void Update() => ApplyWindowsRoundedRegion(window, cornerRadius);
        window.SizeChanged += (_, _) => Update();
        window.Opened += (_, _) => Update();
        Update();
    }

    [SupportedOSPlatform("windows")]
    private static void ApplyWindowsRoundedRegion(Window window, double cornerRadius)
    {
        var handle = window.TryGetPlatformHandle();
        if (handle?.Handle is not IntPtr hwnd || hwnd == IntPtr.Zero)
        {
            return;
        }

        var scaling = window.DesktopScaling;
        var widthPx = (int)Math.Round(window.Bounds.Width * scaling);
        var heightPx = (int)Math.Round(window.Bounds.Height * scaling);
        if (widthPx <= 0 || heightPx <= 0)
        {
            return;
        }

        var radiusPx = (int)Math.Round(cornerRadius * scaling);
        var maxRadius = Math.Min(widthPx, heightPx) / 2;
        radiusPx = Math.Max(0, Math.Min(radiusPx, maxRadius));
        var diameter = radiusPx * 2;

        // CreateRoundRectRgn uses an exclusive bottom-right, so pass width+1
        // and height+1 so the region includes the full client area.
        var region = CreateRoundRectRgn(0, 0, widthPx + 1, heightPx + 1, diameter, diameter);
        if (region == IntPtr.Zero)
        {
            return;
        }

        var result = SetWindowRgn(hwnd, region, bRedraw: true);
        if (result == 0)
        {
            // SetWindowRgn failed — caller is responsible for cleanup.
            DeleteObject(region);
            return;
        }

        // On success the OS takes ownership of the region and will delete
        // it later. Do NOT call DeleteObject here, doing so can crash the
        // window.
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateRoundRectRgn(int nLeftRect, int nTopRect, int nRightRect, int nBottomRect, int nWidthEllipse, int nHeightEllipse);

    [DllImport("user32.dll")]
    private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);
}
