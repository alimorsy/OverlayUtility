using System.Globalization;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;

namespace OverlayUtility.Platform.Linux.Metrics;

public sealed class LinuxSystemMetricsProvider : ISystemMetricsProvider
{
    // _baselineLock guards the CPU baseline fields against concurrent GetSnapshotAsync
    // callers. Same reasoning as the Windows provider: without the lock, overlapping calls
    // can read a partially-updated baseline and compute wildly wrong CPU deltas.
    private readonly object _baselineLock = new();
    private long _lastIdle;
    private long _lastTotal;
    private bool _hasBaseline;

    public async Task<SystemMetricsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cpuUsage = await TryGetCpuUsageAsync(cancellationToken);
        var memoryUsage = await TryGetMemoryUsageAsync(cancellationToken);

        return new SystemMetricsSnapshot(
            CapturedAtUtc: DateTimeOffset.UtcNow,
            CpuUsagePercent: cpuUsage,
            MemoryUsagePercent: memoryUsage);
    }

    private async Task<double> TryGetCpuUsageAsync(CancellationToken cancellationToken)
    {
        string[] lines;
        try
        {
            lines = await File.ReadAllLinesAsync("/proc/stat", cancellationToken);
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }

        var firstLine = lines.FirstOrDefault(line => line.StartsWith("cpu ", StringComparison.Ordinal));
        if (string.IsNullOrWhiteSpace(firstLine))
        {
            return 0;
        }

        // Parse defensively: a corrupted /proc/stat line (kernel mismatch, container oddity)
        // previously crashed GetSnapshotAsync with FormatException. TryParseTokens returns 0
        // for non-numeric tokens so the method keeps its "Try" semantics.
        var values = TryParseLongTokens(firstLine);

        if (values.Length < 4)
        {
            return 0;
        }

        var idle = values[3];
        var total = values.Sum();

        lock (_baselineLock)
        {
            if (!_hasBaseline)
            {
                _lastIdle = idle;
                _lastTotal = total;
                _hasBaseline = true;
                return 0;
            }

            var idleDelta = idle - _lastIdle;
            var totalDelta = total - _lastTotal;

            _lastIdle = idle;
            _lastTotal = total;

            if (totalDelta <= 0)
            {
                return 0;
            }

            return Math.Clamp((1d - ((double)idleDelta / totalDelta)) * 100d, 0, 100);
        }
    }

    private static async Task<double> TryGetMemoryUsageAsync(CancellationToken cancellationToken)
    {
        string[] lines;
        try
        {
            lines = await File.ReadAllLinesAsync("/proc/meminfo", cancellationToken);
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }

        long? totalKb = null;
        long? availableKb = null;

        foreach (var line in lines)
        {
            if (line.StartsWith("MemTotal:", StringComparison.Ordinal))
            {
                totalKb = ParseKilobytes(line);
            }
            else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal))
            {
                availableKb = ParseKilobytes(line);
            }
        }

        if (totalKb is null || availableKb is null || totalKb <= 0)
        {
            return 0;
        }

        var usedKb = totalKb.Value - availableKb.Value;
        return Math.Clamp((usedKb * 100d) / totalKb.Value, 0, 100);
    }

    private static long ParseKilobytes(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            return 0;
        }

        // TryParse keeps the method's "Try" semantics honest. A malformed /proc/meminfo line
        // falls through to 0 instead of throwing FormatException from the async path.
        return long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;
    }

    private static long[] TryParseLongTokens(string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length <= 1)
        {
            return Array.Empty<long>();
        }

        var values = new long[parts.Length - 1];
        for (var i = 1; i < parts.Length; i++)
        {
            values[i - 1] = long.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : 0;
        }

        return values;
    }
}
