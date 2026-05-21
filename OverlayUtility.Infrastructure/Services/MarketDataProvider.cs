using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace OverlayUtility.Infrastructure.Services;

public sealed class MarketDataProvider : IMarketDataProvider
{
    private readonly HttpClient _httpClient;

    public MarketDataProvider(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<MarketQuote> GetQuoteAsync(MarketWidgetConfig configuration, CancellationToken cancellationToken)
    {
        try
        {
            return configuration.Kind switch
            {
                OverlayWidgetKind.FxRate => await GetFxQuoteAsync(configuration, cancellationToken),
                OverlayWidgetKind.CryptoPrice => await GetCryptoQuoteAsync(configuration, cancellationToken),
                OverlayWidgetKind.StockPrice => await GetStockQuoteAsync(configuration, cancellationToken),
                OverlayWidgetKind.GoldRate => await GetGoldQuoteAsync(configuration, cancellationToken),
                _ => CreateErrorQuote(configuration, "Unsupported market widget kind."),
            };
        }
        // Narrow to the expected transient/parse error families. Anything outside this list
        // (NullReferenceException, etc.) indicates a bug in our own parsing code and should
        // propagate to the widget framework / global handlers rather than be silently
        // translated into a generic error quote.
        catch (Exception ex) when (ex is HttpRequestException
            or TaskCanceledException
            or OperationCanceledException
            or JsonException
            or NotSupportedException
            or FormatException
            or InvalidOperationException)
        {
            return CreateErrorQuote(configuration, ex.Message);
        }
    }

    private async Task<MarketQuote> GetFxQuoteAsync(MarketWidgetConfig configuration, CancellationToken cancellationToken)
    {
        var pair = configuration.Symbol.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (pair.Length != 2)
        {
            return CreateErrorQuote(configuration, "FX pair must be in BASE:QUOTE format.");
        }

        var response = await _httpClient.GetFromJsonAsync<ExchangeRateApiResponse>(
            $"https://open.er-api.com/v6/latest/{pair[0]}",
            cancellationToken);

        if (response?.Rates is null || !response.Rates.TryGetValue(pair[1], out var rate))
        {
            return CreateErrorQuote(configuration, "FX rate unavailable.");
        }

        return new MarketQuote(
            WidgetId: configuration.WidgetId,
            Symbol: configuration.Symbol,
            QuoteCurrency: pair[1],
            Value: rate,
            AsOfUtc: DateTimeOffset.UtcNow,
            State: WidgetFetchState.Success,
            ErrorMessage: null);
    }

    private async Task<MarketQuote> GetCryptoQuoteAsync(MarketWidgetConfig configuration, CancellationToken cancellationToken)
    {
        var parts = configuration.Symbol.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            return CreateErrorQuote(configuration, "Crypto symbol must be in ID:QUOTE format.");
        }

        var response = await _httpClient.GetFromJsonAsync<Dictionary<string, Dictionary<string, decimal>>>(
            $"https://api.coingecko.com/api/v3/simple/price?ids={Uri.EscapeDataString(parts[0])}&vs_currencies={Uri.EscapeDataString(parts[1])}",
            cancellationToken);

        if (response is null
            || !response.TryGetValue(parts[0], out var quoteMap)
            || !quoteMap.TryGetValue(parts[1], out var price))
        {
            return CreateErrorQuote(configuration, "Crypto quote unavailable.");
        }

        return new MarketQuote(
            WidgetId: configuration.WidgetId,
            Symbol: configuration.Symbol,
            QuoteCurrency: parts[1].ToUpperInvariant(),
            Value: price,
            AsOfUtc: DateTimeOffset.UtcNow,
            State: WidgetFetchState.Success,
            ErrorMessage: null);
    }

    private async Task<MarketQuote> GetStockQuoteAsync(MarketWidgetConfig configuration, CancellationToken cancellationToken)
    {
        var response = await _httpClient.GetStringAsync(
            $"https://stooq.com/q/l/?s={Uri.EscapeDataString(configuration.Symbol)}&i=d",
            cancellationToken);

        var lines = response.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0)
        {
            return CreateErrorQuote(configuration, "Stock quote unavailable.");
        }

        var columns = lines[0].Split(',', StringSplitOptions.TrimEntries);
        if (columns.Length < 7 || !decimal.TryParse(columns[6], NumberStyles.Any, CultureInfo.InvariantCulture, out var closePrice))
        {
            return CreateErrorQuote(configuration, "Stock quote parsing failed.");
        }

        return new MarketQuote(
            WidgetId: configuration.WidgetId,
            Symbol: configuration.Symbol,
            QuoteCurrency: configuration.QuoteCurrency,
            Value: closePrice,
            AsOfUtc: DateTimeOffset.UtcNow,
            State: WidgetFetchState.Success,
            ErrorMessage: null);
    }

    private async Task<MarketQuote> GetGoldQuoteAsync(MarketWidgetConfig configuration, CancellationToken cancellationToken)
    {
        var response = await _httpClient.GetFromJsonAsync<GoldApiResponse>(
            "https://api.gold-api.com/price/XAU",
            cancellationToken);

        if (response?.Price is null)
        {
            return CreateErrorQuote(configuration, "Gold quote unavailable.");
        }

        var value = response.Price.Value;
        if (!string.Equals(configuration.QuoteCurrency, "USD", StringComparison.OrdinalIgnoreCase))
        {
            var fxQuote = await GetFxQuoteAsync(
                configuration with
                {
                    Kind = OverlayWidgetKind.FxRate,
                    Symbol = $"USD:{configuration.QuoteCurrency}",
                },
                cancellationToken);

            if (fxQuote.Value is null)
            {
                return CreateErrorQuote(configuration, "Gold FX conversion unavailable.");
            }

            value *= fxQuote.Value.Value;
        }

        return new MarketQuote(
            WidgetId: configuration.WidgetId,
            Symbol: configuration.Symbol,
            QuoteCurrency: configuration.QuoteCurrency,
            Value: value,
            AsOfUtc: DateTimeOffset.UtcNow,
            State: WidgetFetchState.Success,
            ErrorMessage: null);
    }

    private static MarketQuote CreateErrorQuote(MarketWidgetConfig configuration, string errorMessage)
    {
        return new MarketQuote(
            WidgetId: configuration.WidgetId,
            Symbol: configuration.Symbol,
            QuoteCurrency: configuration.QuoteCurrency,
            Value: null,
            AsOfUtc: DateTimeOffset.UtcNow,
            State: WidgetFetchState.Error,
            ErrorMessage: errorMessage);
    }

    private sealed record ExchangeRateApiResponse(Dictionary<string, decimal> Rates);

    private sealed record GoldApiResponse(decimal? Price);
}
