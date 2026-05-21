using OverlayUtility.Core.Diagnostics;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace OverlayUtility.Infrastructure.Services;

public sealed class TopicWatcherService : ITopicWatcherService
{
    private readonly IAppErrorReporter _errorReporter;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly INotificationService _notificationService;
    private readonly IRunHistoryStore _runHistoryStore;
    private readonly ISettingsStore _settingsStore;
    private readonly TimeProvider _timeProvider;

    public TopicWatcherService(
        ISettingsStore settingsStore,
        IRunHistoryStore runHistoryStore,
        IHttpClientFactory httpClientFactory,
        INotificationService notificationService,
        IAppErrorReporter errorReporter,
        TimeProvider timeProvider)
    {
        _settingsStore = settingsStore;
        _runHistoryStore = runHistoryStore;
        _httpClientFactory = httpClientFactory;
        _notificationService = notificationService;
        _errorReporter = errorReporter;
        _timeProvider = timeProvider;
    }

    public async Task CheckAsync(CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        var watchers = await _settingsStore.GetTopicWatchersAsync(cancellationToken);

        foreach (var watcher in watchers.Where(watcher => watcher.Enabled && IsDue(watcher, now)))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var results = watcher.ProviderType switch
                {
                    TopicWatcherProviderType.HackerNews => await FetchHackerNewsResultsAsync(watcher, cancellationToken),
                    _ => Array.Empty<TopicWatcherResult>(),
                };

                var existingExternalIds = (await _runHistoryStore.GetTopicWatcherResultsAsync(watcher.Id, cancellationToken))
                    .Select(result => result.ExternalId)
                    .ToHashSet(StringComparer.Ordinal);

                foreach (var result in results.Where(result => !existingExternalIds.Contains(result.ExternalId)))
                {
                    // Notify first, then persist the result already marked as notified. The
                    // previous implementation upserted twice — once before and once after the
                    // notification — which doubled the write cost on every new hit.
                    await _notificationService.NotifyAsync(watcher.Name, result.Title, cancellationToken);
                    await _runHistoryStore.UpsertTopicWatcherResultAsync(result with { IsNotified = true }, cancellationToken);
                }

                await _settingsStore.UpsertTopicWatcherAsync(
                    watcher with
                    {
                        LastRunUtc = now,
                        LastSuccessUtc = now,
                    },
                    cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Per-watcher failure: report, update LastRunUtc (so IsDue throttles retries),
                // but leave LastSuccessUtc untouched so the UI can still distinguish a healthy
                // watcher from one that's been silently broken for hours.
                _errorReporter.Report(
                    source: "TopicWatcherService",
                    operation: $"Run topic watcher '{watcher.Name}'",
                    exception: ex,
                    severity: ErrorSeverity.Warning);
                await _settingsStore.UpsertTopicWatcherAsync(watcher with { LastRunUtc = now }, cancellationToken);
            }
        }
    }

    private async Task<IReadOnlyList<TopicWatcherResult>> FetchHackerNewsResultsAsync(TopicWatcher watcher, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient(nameof(TopicWatcherService));
        var uri = $"https://hn.algolia.com/api/v1/search?tags=story&query={Uri.EscapeDataString(watcher.Query)}";
        var response = await client.GetFromJsonAsync<HackerNewsSearchResponse>(uri, cancellationToken);

        if (response?.Hits is null)
        {
            return [];
        }

        return response.Hits
            .Where(hit => !string.IsNullOrWhiteSpace(hit.ObjectId))
            .Select(
                hit => new TopicWatcherResult(
                    Id: $"{watcher.Id}:{hit.ObjectId}",
                    WatcherId: watcher.Id,
                    ExternalId: hit.ObjectId!,
                    Title: hit.Title ?? hit.StoryTitle ?? watcher.Query,
                    Url: string.IsNullOrWhiteSpace(hit.Url)
                        ? $"https://news.ycombinator.com/item?id={hit.ObjectId}"
                        : hit.Url!,
                    DiscoveredAtUtc: hit.CreatedAtI.HasValue
                        ? DateTimeOffset.FromUnixTimeSeconds(hit.CreatedAtI.Value)
                        : DateTimeOffset.UtcNow,
                    IsNotified: false))
            .Take(10)
            .ToArray();
    }

    private static bool IsDue(TopicWatcher watcher, DateTimeOffset nowUtc)
    {
        if (watcher.LastRunUtc is null)
        {
            return true;
        }

        return watcher.LastRunUtc.Value.AddHours(watcher.FrequencyHours) <= nowUtc;
    }

    private sealed record HackerNewsSearchResponse(HackerNewsHit[] Hits);

    private sealed record HackerNewsHit
    {
        [JsonPropertyName("objectID")]
        public string? ObjectId { get; init; }

        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("story_title")]
        public string? StoryTitle { get; init; }

        [JsonPropertyName("url")]
        public string? Url { get; init; }

        [JsonPropertyName("created_at_i")]
        public long? CreatedAtI { get; init; }
    }
}
