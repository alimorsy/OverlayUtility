using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.Diagnostics;

namespace OverlayUtility.Infrastructure.Services;

public sealed class InternetProbeService : IInternetProbeService
{
    private const string DefaultTarget = "https://www.cloudflare.com/cdn-cgi/trace";
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan StatisticsRetention = TimeSpan.FromHours(1);

    private readonly HttpClient _httpClient;
    private readonly TimeProvider _timeProvider;
    private readonly object _syncRoot = new();
    private readonly Dictionary<string, ProbeTracker> _trackers = new(StringComparer.Ordinal);

    public InternetProbeService(HttpClient httpClient, TimeProvider timeProvider)
    {
        _httpClient = httpClient;
        _timeProvider = timeProvider;
    }

    public async Task<InternetHealthSnapshot> ProbeAsync(string probeKey, string? target, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(probeKey);

        var resolvedTarget = ResolveTarget(target);
        using var request = new HttpRequestMessage(HttpMethod.Get, resolvedTarget);
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(ProbeTimeout);

        var stopwatch = Stopwatch.StartNew();

        try
        {
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutSource.Token);
            stopwatch.Stop();

            response.EnsureSuccessStatusCode();

            var now = _timeProvider.GetUtcNow();
            var latency = stopwatch.Elapsed.TotalMilliseconds;

            lock (_syncRoot)
            {
                return GetOrCreateTrackerLocked(probeKey, resolvedTarget)
                    .RecordSuccess(now, latency);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or TaskCanceledException)
        {
            stopwatch.Stop();
            var now = _timeProvider.GetUtcNow();

            lock (_syncRoot)
            {
                return GetOrCreateTrackerLocked(probeKey, resolvedTarget)
                    .RecordFailure(now, NormalizeErrorMessage(ex));
            }
        }
    }

    public InternetHealthStatisticsSnapshot GetStatisticsSnapshot(string probeKey, string? target = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(probeKey);

        lock (_syncRoot)
        {
            if (!_trackers.TryGetValue(probeKey, out var tracker))
            {
                return InternetHealthStatisticsSnapshot.Empty(probeKey, ResolveTarget(target));
            }

            return tracker.CreateStatisticsSnapshot(_timeProvider.GetUtcNow());
        }
    }

    public void RemoveProbe(string probeKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(probeKey);

        lock (_syncRoot)
        {
            _trackers.Remove(probeKey);
        }
    }

    private ProbeTracker GetOrCreateTrackerLocked(string probeKey, string target)
    {
        if (_trackers.TryGetValue(probeKey, out var existing))
        {
            existing.UpdateTarget(target);
            return existing;
        }

        var created = new ProbeTracker(probeKey, target);
        _trackers[probeKey] = created;
        return created;
    }

    private static string ResolveTarget(string? target)
    {
        return string.IsNullOrWhiteSpace(target)
            ? DefaultTarget
            : target.Trim();
    }

    private static string NormalizeErrorMessage(Exception ex)
    {
        return ex switch
        {
            OperationCanceledException => "Timed out",
            HttpRequestException httpRequestException when !string.IsNullOrWhiteSpace(httpRequestException.Message) => httpRequestException.Message,
            _ => ex.Message,
        };
    }

    private sealed class ProbeTracker
    {
        private readonly Queue<ProbeObservation> _recentObservations = new();
        private readonly string _probeKey;

        private string _target;
        private DateTimeOffset? _startedAtUtc;
        private DateTimeOffset? _lastProbeAtUtc;
        private DateTimeOffset? _lastSuccessfulProbeUtc;
        private ProbeObservation? _mostRecentObservation;
        private int _consecutiveFailureCount;
        private int _totalProbeCount;
        private int _totalDroppedProbeCount;
        private int _totalSuccessfulProbeCount;
        private double _cumulativeLatencyMilliseconds;

        public ProbeTracker(string probeKey, string target)
        {
            _probeKey = probeKey;
            _target = target;
        }

        public void UpdateTarget(string target)
        {
            _target = target;
        }

        public InternetHealthSnapshot RecordSuccess(DateTimeOffset now, double latencyMilliseconds)
        {
            _startedAtUtc ??= now;
            _lastProbeAtUtc = now;
            _lastSuccessfulProbeUtc = now;
            _consecutiveFailureCount = 0;
            _totalProbeCount++;
            _totalSuccessfulProbeCount++;
            _cumulativeLatencyMilliseconds += latencyMilliseconds;

            EnqueueObservation(new ProbeObservation(now, true, latencyMilliseconds));

            var lastMinute = ComputeAggregate(now, TimeSpan.FromMinutes(1));
            var rollingAverage = lastMinute.AverageLatencyMilliseconds ?? LifetimeAverageLatencyMilliseconds;

            return new InternetHealthSnapshot(
                ProbeKey: _probeKey,
                Target: _target,
                CapturedAtUtc: now,
                IsOnline: true,
                CurrentLatencyMilliseconds: latencyMilliseconds,
                AverageLatencyMilliseconds: rollingAverage,
                LastSuccessfulProbeUtc: _lastSuccessfulProbeUtc,
                ConsecutiveFailureCount: _consecutiveFailureCount,
                TotalProbeCount: _totalProbeCount,
                TotalDroppedProbeCount: _totalDroppedProbeCount,
                State: WidgetFetchState.Success,
                ErrorMessage: null);
        }

        public InternetHealthSnapshot RecordFailure(DateTimeOffset now, string errorMessage)
        {
            _startedAtUtc ??= now;
            _lastProbeAtUtc = now;
            _consecutiveFailureCount++;
            _totalProbeCount++;
            _totalDroppedProbeCount++;

            EnqueueObservation(new ProbeObservation(now, false, null));

            var lastMinute = ComputeAggregate(now, TimeSpan.FromMinutes(1));
            var rollingAverage = lastMinute.AverageLatencyMilliseconds ?? LifetimeAverageLatencyMilliseconds;

            return new InternetHealthSnapshot(
                ProbeKey: _probeKey,
                Target: _target,
                CapturedAtUtc: now,
                IsOnline: false,
                CurrentLatencyMilliseconds: null,
                AverageLatencyMilliseconds: rollingAverage,
                LastSuccessfulProbeUtc: _lastSuccessfulProbeUtc,
                ConsecutiveFailureCount: _consecutiveFailureCount,
                TotalProbeCount: _totalProbeCount,
                TotalDroppedProbeCount: _totalDroppedProbeCount,
                State: WidgetFetchState.Error,
                ErrorMessage: errorMessage);
        }

        public InternetHealthStatisticsSnapshot CreateStatisticsSnapshot(DateTimeOffset now)
        {
            TrimExpiredObservations(now);

            var currentLatency = _mostRecentObservation is { Succeeded: true, LatencyMilliseconds: not null }
                ? _mostRecentObservation.LatencyMilliseconds
                : null;
            var isOnline = _mostRecentObservation is { Succeeded: true };

            // Compute all three rolling windows in a single pass over the queue. Previously each
            // call walked the queue independently and allocated intermediate arrays, costing
            // O(n * 3) per dashboard tick.
            var lastMinuteCutoff = now - TimeSpan.FromMinutes(1);
            var lastFifteenCutoff = now - TimeSpan.FromMinutes(15);
            var lastHourCutoff = now - TimeSpan.FromHours(1);

            var minuteAccumulator = default(AggregateAccumulator);
            var fifteenAccumulator = default(AggregateAccumulator);
            var hourAccumulator = default(AggregateAccumulator);

            foreach (var observation in _recentObservations)
            {
                if (observation.CapturedAtUtc >= lastHourCutoff)
                {
                    hourAccumulator.Add(observation);
                    if (observation.CapturedAtUtc >= lastFifteenCutoff)
                    {
                        fifteenAccumulator.Add(observation);
                        if (observation.CapturedAtUtc >= lastMinuteCutoff)
                        {
                            minuteAccumulator.Add(observation);
                        }
                    }
                }
            }

            return new InternetHealthStatisticsSnapshot(
                ProbeKey: _probeKey,
                Target: _target,
                StartedAtUtc: _startedAtUtc,
                LastProbeAtUtc: _lastProbeAtUtc,
                LastSuccessfulProbeUtc: _lastSuccessfulProbeUtc,
                IsOnline: isOnline,
                CurrentLatencyMilliseconds: currentLatency,
                ConsecutiveFailureCount: _consecutiveFailureCount,
                LastMinute: minuteAccumulator.ToAggregate(),
                LastFifteenMinutes: fifteenAccumulator.ToAggregate(),
                LastHour: hourAccumulator.ToAggregate(),
                Lifetime: new InternetHealthAggregate(
                    ProbeCount: _totalProbeCount,
                    SuccessfulProbeCount: _totalSuccessfulProbeCount,
                    DroppedProbeCount: _totalDroppedProbeCount,
                    AverageLatencyMilliseconds: LifetimeAverageLatencyMilliseconds));
        }

        private double? LifetimeAverageLatencyMilliseconds => _totalSuccessfulProbeCount == 0
            ? null
            : _cumulativeLatencyMilliseconds / _totalSuccessfulProbeCount;

        private void EnqueueObservation(ProbeObservation observation)
        {
            _recentObservations.Enqueue(observation);
            _mostRecentObservation = observation;
            TrimExpiredObservations(observation.CapturedAtUtc);
        }

        private void TrimExpiredObservations(DateTimeOffset now)
        {
            var cutoff = now - StatisticsRetention;
            while (_recentObservations.Count > 0 && _recentObservations.Peek().CapturedAtUtc < cutoff)
            {
                _recentObservations.Dequeue();
            }
        }

        private InternetHealthAggregate ComputeAggregate(DateTimeOffset now, TimeSpan window)
        {
            var cutoff = now - window;
            var accumulator = default(AggregateAccumulator);

            foreach (var observation in _recentObservations)
            {
                if (observation.CapturedAtUtc >= cutoff)
                {
                    accumulator.Add(observation);
                }
            }

            return accumulator.ToAggregate();
        }
    }

    private struct AggregateAccumulator
    {
        public int ProbeCount;
        public int SuccessfulCount;
        public int DroppedCount;
        public double LatencySum;

        public void Add(ProbeObservation observation)
        {
            ProbeCount++;
            if (observation.Succeeded)
            {
                SuccessfulCount++;
                if (observation.LatencyMilliseconds is { } latency)
                {
                    LatencySum += latency;
                }
            }
            else
            {
                DroppedCount++;
            }
        }

        public readonly InternetHealthAggregate ToAggregate()
        {
            return new InternetHealthAggregate(
                ProbeCount: ProbeCount,
                SuccessfulProbeCount: SuccessfulCount,
                DroppedProbeCount: DroppedCount,
                AverageLatencyMilliseconds: SuccessfulCount == 0 ? null : LatencySum / SuccessfulCount);
        }
    }

    private sealed record ProbeObservation(
        DateTimeOffset CapturedAtUtc,
        bool Succeeded,
        double? LatencyMilliseconds);
}
