using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using OverlayUtility.Infrastructure.Services;
using OverlayUtility.Infrastructure.Tests.Fakes;
using System.Net;
using System.Text;

namespace OverlayUtility.Infrastructure.Tests;

public class TopicWatcherServiceTests
{
    [Fact]
    public async Task CheckAsync_Notifies_Only_For_New_Results()
    {
        var watcher = new TopicWatcher(
            Id: "hn-dotnet",
            Name: ".NET",
            Query: ".NET",
            ProviderType: TopicWatcherProviderType.HackerNews,
            Enabled: true,
            FrequencyHours: 12,
            LastRunUtc: DateTimeOffset.UtcNow.AddHours(-13),
            LastSuccessUtc: null);

        var runHistory = new InMemoryRunHistoryStore().SeedTopicWatcherResults(
            new TopicWatcherResult("hn-dotnet:123", "hn-dotnet", "123", "Existing", "https://example.com/123", DateTimeOffset.UtcNow.AddHours(-1), true));
        var settings = new InMemorySettingsStore(runHistory).SeedTopicWatchers(watcher);
        var notifications = new RecordingNotificationService();
        var httpClientFactory = new FakeHttpClientFactory(
            """
            {
              "hits": [
                { "objectID": "123", "title": "Existing", "url": "https://example.com/123", "created_at_i": 1710000000 },
                { "objectID": "456", "title": "Fresh result", "url": "https://example.com/456", "created_at_i": 1710003600 }
              ]
            }
            """);
        var service = new TopicWatcherService(settings, runHistory, httpClientFactory, notifications, NullAppErrorReporter.Instance, TimeProvider.System);

        await service.CheckAsync(CancellationToken.None);

        Assert.Single(notifications.Notifications);
        Assert.Equal("Fresh result", notifications.Notifications[0].Message);

        var results = await runHistory.GetTopicWatcherResultsAsync("hn-dotnet", CancellationToken.None);
        Assert.Equal(2, results.Count);
        Assert.Contains(results, result => result.ExternalId == "456" && result.IsNotified);
    }

    private sealed class RecordingNotificationService : INotificationService
    {
        public List<(string Title, string Message)> Notifications { get; } = [];

        public Task NotifyAsync(string title, string message, CancellationToken cancellationToken)
        {
            Notifications.Add((title, message));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeHttpClientFactory : IHttpClientFactory
    {
        private readonly string _json;

        public FakeHttpClientFactory(string json)
        {
            _json = json;
        }

        public HttpClient CreateClient(string name)
        {
            return new HttpClient(new StaticJsonHandler(_json), disposeHandler: true);
        }
    }

    private sealed class StaticJsonHandler : HttpMessageHandler
    {
        private readonly string _json;

        public StaticJsonHandler(string json)
        {
            _json = json;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(_json, Encoding.UTF8, "application/json"),
                });
        }
    }
}
