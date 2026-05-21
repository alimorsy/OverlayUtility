namespace OverlayUtility.Core.Models;

public sealed record MarketQuote(
    string WidgetId,
    string Symbol,
    string QuoteCurrency,
    decimal? Value,
    DateTimeOffset AsOfUtc,
    WidgetFetchState State,
    string? ErrorMessage);
