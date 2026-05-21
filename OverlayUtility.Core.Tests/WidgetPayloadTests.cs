using OverlayUtility.Core.Models;
using System.Text.Json;

namespace OverlayUtility.Core.Tests;

public sealed class WidgetPayloadTests
{
    [Fact]
    public void None_Returns_The_Same_Empty_Payload_Singleton()
    {
        Assert.Same(WidgetPayload.None, WidgetPayload.None);
        Assert.IsType<EmptyWidgetPayload>(WidgetPayload.None);
    }

    [Fact]
    public void CreateDefault_Uses_None_When_Payload_Is_Not_Provided()
    {
        var configuration = WidgetConfiguration.CreateDefault(
            id: "clock-1",
            kind: OverlayWidgetKind.Clock,
            displayName: "Clock",
            sortOrder: 0);

        Assert.Same(WidgetPayload.None, configuration.Payload);
    }

    [Fact]
    public void CreateDefault_Accepts_Typed_Market_Payload()
    {
        var configuration = WidgetConfiguration.CreateDefault(
            id: "fx-1",
            kind: OverlayWidgetKind.FxRate,
            displayName: "USD/EGP",
            sortOrder: 0,
            payload: new MarketWidgetPayload("USD:EGP", "EGP", "frankfurter"));

        var payload = Assert.IsType<MarketWidgetPayload>(configuration.Payload);
        Assert.Equal("USD:EGP", payload.Symbol);
        Assert.Equal("EGP", payload.QuoteCurrency);
        Assert.Equal("frankfurter", payload.ProviderKey);
    }

    [Theory]
    [InlineData(typeof(EmptyWidgetPayload))]
    [InlineData(typeof(InternetWidgetPayload))]
    [InlineData(typeof(MarketWidgetPayload))]
    [InlineData(typeof(LaunchActionWidgetPayload))]
    public void WidgetPayload_RoundTrips_Through_Json_With_A_Kind_Discriminator(Type payloadType)
    {
        WidgetPayload original = payloadType switch
        {
            _ when payloadType == typeof(EmptyWidgetPayload) => new EmptyWidgetPayload(),
            _ when payloadType == typeof(InternetWidgetPayload) => new InternetWidgetPayload("https://example.com/probe"),
            _ when payloadType == typeof(MarketWidgetPayload) => new MarketWidgetPayload("BTC:USD", "USD", "coingecko"),
            _ when payloadType == typeof(LaunchActionWidgetPayload) => new LaunchActionWidgetPayload("run-notepad"),
            _ => throw new InvalidOperationException(),
        };

        var json = JsonSerializer.Serialize(original);
        var roundTripped = JsonSerializer.Deserialize<WidgetPayload>(json);

        Assert.NotNull(roundTripped);
        Assert.Equal(original, roundTripped);
        // Tag should include a "kind" property so persistence can disambiguate polymorphic payloads.
        Assert.Contains("\"kind\":", json, StringComparison.Ordinal);
    }
}
