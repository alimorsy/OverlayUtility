namespace OverlayUtility.Core.Models;

public sealed record MarketWidgetConfig(
    string WidgetId,
    OverlayWidgetKind Kind,
    string Symbol,
    string QuoteCurrency,
    int PollIntervalSeconds,
    string? ProviderKey);
