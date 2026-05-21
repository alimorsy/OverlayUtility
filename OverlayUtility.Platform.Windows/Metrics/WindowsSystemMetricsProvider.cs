using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Platform.Windows.Metrics;

[SupportedOSPlatform("windows")]
public sealed class WindowsSystemMetricsProvider : ISystemMetricsProvider
{
    // _baselineLock guards the four CPU baseline fields against concurrent GetSnapshotAsync
    // callers. Without the lock, two overlapping refreshes could observe _hasBaseline = true
    // while still seeing default timestamp values, producing wildly incorrect CPU deltas.
    private readonly object _baselineLock = new();
    private ulong _lastIdleTime;
    private ulong _lastKernelTime;
    private ulong _lastUserTime;
    private bool _hasBaseline;

    public Task<SystemMetricsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cpuUsage = TryGetCpuUsage();
        var memoryUsage = TryGetMemoryUsage();

        return Task.FromResult(
            new SystemMetricsSnapshot(
                CapturedAtUtc: DateTimeOffset.UtcNow,
                CpuUsagePercent: cpuUsage,
                MemoryUsagePercent: memoryUsage));
    }

    private double TryGetCpuUsage()
    {
        if (!GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
        {
            return 0;
        }

        var idle = ToUInt64(idleTime);
        var kernel = ToUInt64(kernelTime);
        var user = ToUInt64(userTime);

        lock (_baselineLock)
        {
            if (!_hasBaseline)
            {
                _lastIdleTime = idle;
                _lastKernelTime = kernel;
                _lastUserTime = user;
                _hasBaseline = true;
                return 0;
            }

            var idleDelta = idle - _lastIdleTime;
            var kernelDelta = kernel - _lastKernelTime;
            var userDelta = user - _lastUserTime;
            var totalDelta = kernelDelta + userDelta;

            _lastIdleTime = idle;
            _lastKernelTime = kernel;
            _lastUserTime = user;

            if (totalDelta == 0)
            {
                return 0;
            }

            var busyDelta = totalDelta - idleDelta;
            return Math.Clamp((busyDelta * 100d) / totalDelta, 0, 100);
        }
    }

    private static double TryGetMemoryUsage()
    {
        var status = new MemoryStatusEx();
        status.Length = (uint)Marshal.SizeOf<MemoryStatusEx>();

        if (!GlobalMemoryStatusEx(ref status))
        {
            return 0;
        }

        return Math.Clamp(status.MemoryLoad, 0, 100);
    }

    private static ulong ToUInt64(FileTime fileTime)
    {
        return ((ulong)fileTime.HighDateTime << 32) | fileTime.LowDateTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(
        out FileTime idleTime,
        out FileTime kernelTime,
        out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }
}
