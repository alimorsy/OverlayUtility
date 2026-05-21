using OverlayUtility.Infrastructure.Services;
using System.Net;
using System.Text;

namespace OverlayUtility.Infrastructure.Tests;

public class InternetProbeServiceTests
{
    [Fact]
    public async Task ProbeAsync_Tracks_Rolling_And_Lifetime_Statistics_Per_Probe_Key()
    {
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(2026, 4, 7, 12, 0, 0, TimeSpan.Zero));
        var handler = new SequenceHttpMessageHandler(
        [
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("ok", Encoding.UTF8, "text/plain"),
            },
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("ok", Encoding.UTF8, "text/plain"),
            },
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent("down", Encoding.UTF8, "text/plain"),
            },
        ]);
        var service = new InternetProbeService(new HttpClient(handler, disposeHandler: true), timeProvider);

        await service.ProbeAsync("internet-a", "https://example.com/health", CancellationToken.None);
        timeProvider.Advance(TimeSpan.FromSeconds(10));
        await service.ProbeAsync("internet-a", "https://example.com/health", CancellationToken.None);
        timeProvider.Advance(TimeSpan.FromSeconds(10));
        await service.ProbeAsync("internet-a", "https://example.com/health", CancellationToken.None);

        var statistics = service.GetStatisticsSnapshot("internet-a");

        Assert.Equal("internet-a", statistics.ProbeKey);
        Assert.Equal("https://example.com/health", statistics.Target);
        Assert.Equal(3, statistics.Lifetime.ProbeCount);
        Assert.Equal(2, statistics.Lifetime.SuccessfulProbeCount);
        Assert.Equal(1, statistics.Lifetime.DroppedProbeCount);
        Assert.Equal(1, statistics.ConsecutiveFailureCount);
        Assert.Equal(3, statistics.LastMinute.ProbeCount);
        Assert.Equal(33.333333333333336d, statistics.Lifetime.DropPercentage, precision: 6);
    }

    private sealed class SequenceHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses;

        public SequenceHttpMessageHandler(IEnumerable<HttpResponseMessage> responses)
        {
            _responses = new Queue<HttpResponseMessage>(responses);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_responses.Count == 0)
            {
                throw new InvalidOperationException("No response configured.");
            }

            return Task.FromResult(_responses.Dequeue());
        }
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public FakeTimeProvider(DateTimeOffset utcNow)
        {
            _utcNow = utcNow;
        }

        public override DateTimeOffset GetUtcNow()
        {
            return _utcNow;
        }

        public void Advance(TimeSpan by)
        {
            _utcNow = _utcNow.Add(by);
        }
    }
}
