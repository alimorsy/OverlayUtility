using Microsoft.Extensions.Logging;
using OverlayUtility.Core.Interfaces;
using OverlayUtility.Core.Models;
using System.Globalization;

namespace OverlayUtility.Infrastructure.Widgets;

/// <summary>
/// Market (FX, gold, stock, crypto) widgets. Each configuration has its own poll schedule,
/// and due quotes are fetched in parallel via <see cref="Task.WhenAll{TResult}"/>.
/// </summary>
public sealed class MarketWidgetProvider : IWidgetProvider
{
    private static readonly IReadOnlySet<OverlayWidgetKind> _handledKinds =
        new HashSet<OverlayWidgetKind>
        {
            OverlayWidgetKind.FxRate,
            OverlayWidgetKind.GoldRate,
            OverlayWidgetKind.StockPrice,
            OverlayWidgetKind.CryptoPrice,
        };

    private readonly ILogger<MarketWidgetProvider> _logger;
    private readonly IMarketDataProvider _marketDataProvider;
    private readonly Dictionary<string, MarketQuote> _lastQuotes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _nextRefreshUtcByWidgetId = new(StringComparer.Ordinal);

    public MarketWidgetProvider(IMarketDataProvider marketDataProvider, ILogger<MarketWidgetProvider> logger)
    {
        _marketDataProvider = marketDataProvider;
        _logger = logger;
    }

    public IReadOnlySet<OverlayWidgetKind> HandledKinds => _handledKinds;

    public async Task RefreshAsync(
        IReadOnlyList<WidgetConfiguration> enabledConfigurations,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var marketConfigurations = enabledConfigurations
            .Where(configuration => _handledKinds.Contains(configuration.Kind))
            .Select(configuration =>
            {
                var payload = configuration.Payload as MarketWidgetPayload
                    ?? new MarketWidgetPayload(string.Empty, "USD", null);
                return new MarketWidgetConfig(
                    WidgetId: configuration.Id,
                    Kind: configuration.Kind,
                    Symbol: payload.Symbol,
                    QuoteCurrency: string.IsNullOrWhiteSpace(payload.QuoteCurrency) ? "USD" : payload.QuoteCurrency,
                    PollIntervalSeconds: configuration.PollIntervalSeconds,
                    ProviderKey: payload.ProviderKey);
            })
            .ToArray();

        if (marketConfigurations.Length == 0)
        {
            _lastQuotes.Clear();
            _nextRefreshUtcByWidgetId.Clear();
            return;
        }

        var activeWidgetIds = marketConfigurations
            .Select(configuration => configuration.WidgetId)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var staleWidgetId in _nextRefreshUtcByWidgetId.Keys.Except(activeWidgetIds).ToArray())
        {
            _nextRefreshUtcByWidgetId.Remove(staleWidgetId);
            _lastQuotes.Remove(staleWidgetId);
        }

        var dueConfigurations = marketConfigurations
            .Where(configuration =>
                !_lastQuotes.ContainsKey(configuration.WidgetId)
                || !_nextRefreshUtcByWidgetId.TryGetValue(configuration.WidgetId, out var nextRefreshUtc)
                || now >= nextRefreshUtc)
            .ToArray();

        if (dueConfigurations.Length == 0)
        {
            return;
        }

        _logger.LogDebug("Refreshing {Count} due market widget(s).", dueConfigurations.Length);

        var quotes = await Task.WhenAll(
            dueConfigurations.Select(configuration => _marketDataProvider.GetQuoteAsync(configuration, cancellationToken)));

        foreach (var quote in quotes)
        {
            _lastQuotes[quote.WidgetId] = quote;
            if (!string.IsNullOrWhiteSpace(quote.ErrorMessage))
            {
                _logger.LogWarning(
                    "Market quote for widget {WidgetId} ({Symbol}) returned error: {Error}",
                    quote.WidgetId,
                    quote.Symbol,
                    quote.ErrorMessage);
            }
        }

        foreach (var configuration in dueConfigurations)
        {
            _nextRefreshUtcByWidgetId[configuration.WidgetId] =
                now.AddSeconds(Math.Max(1, configuration.PollIntervalSeconds));
        }
    }

    public OverlayWidget Build(WidgetConfiguration configuration)
    {
        var eyebrow = FormatEyebrow(configuration);

        if (!_lastQuotes.TryGetValue(configuration.Id, out var quote))
        {
            return new OverlayWidget(
                Id: configuration.Id,
                Kind: configuration.Kind,
                Order: configuration.SortOrder,
                Title: configuration.DisplayName,
                State: WidgetFetchState.Loading,
                LastUpdatedUtc: null,
                StandardLayout: WidgetLayoutBuilder.BuildStandardLayout(eyebrow, "--", "Loading…"),
                CompactLayout: WidgetLayoutBuilder.BuildCompactLayout(GetCompactTitle(configuration), "--"));
        }

        var primaryText = quote.Value is null
            ? "--"
            : $"{quote.Value:0.##} {quote.QuoteCurrency}";

        var secondaryText = quote.State == WidgetFetchState.Success
            ? $"Updated {quote.AsOfUtc.ToLocalTime():HH:mm}"
            : quote.ErrorMessage ?? "Unavailable";

        return new OverlayWidget(
            Id: configuration.Id,
            Kind: configuration.Kind,
            Order: configuration.SortOrder,
            Title: configuration.DisplayName,
            State: quote.State,
            LastUpdatedUtc: quote.AsOfUtc,
            StandardLayout: WidgetLayoutBuilder.BuildStandardLayout(eyebrow, primaryText, secondaryText),
            CompactLayout: WidgetLayoutBuilder.BuildCompactLayout(GetCompactTitle(configuration), GetCompactPrimary(primaryText)));
    }

    private static string FormatEyebrow(WidgetConfiguration configuration)
    {
        // Market widgets prefer a clean symbol pair as the eyebrow over the user's
        // display name: "USD → EGP" reads as context in a way the display name
        // often doesn't. Fall back to the display name when the payload symbol
        // isn't in a pair format.
        if (configuration.Payload is MarketWidgetPayload payload && payload.Symbol is { Length: > 0 } symbol)
        {
            var parts = symbol.Split(':', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2)
            {
                return $"{parts[0].ToUpperInvariant()} / {parts[1].ToUpperInvariant()}";
            }

            return symbol.ToUpperInvariant();
        }

        return configuration.DisplayName.ToUpperInvariant();
    }

    public void OnWidgetRemoved(string widgetId)
    {
        _lastQuotes.Remove(widgetId);
        _nextRefreshUtcByWidgetId.Remove(widgetId);
    }

    public void InvalidateRefreshSchedule()
    {
        _nextRefreshUtcByWidgetId.Clear();
    }

    private static string GetCompactTitle(WidgetConfiguration configuration)
    {
        return configuration.Kind switch
        {
            OverlayWidgetKind.GoldRate => "Gold",
            OverlayWidgetKind.FxRate => WidgetLayoutBuilder.Shorten(configuration.DisplayName, 7),
            OverlayWidgetKind.StockPrice => WidgetLayoutBuilder.Shorten(configuration.DisplayName, 5),
            OverlayWidgetKind.CryptoPrice => WidgetLayoutBuilder.Shorten(configuration.DisplayName, 5),
            _ => WidgetLayoutBuilder.Shorten(configuration.DisplayName, 6),
        };
    }

    private static string GetCompactPrimary(string primaryText)
    {
        var parts = primaryText.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? primaryText : parts[0];
    }
}
