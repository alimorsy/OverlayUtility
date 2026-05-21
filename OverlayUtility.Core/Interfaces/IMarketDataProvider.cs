using OverlayUtility.Core.Models;

namespace OverlayUtility.Core.Interfaces;

public interface IMarketDataProvider
{
    Task<MarketQuote> GetQuoteAsync(MarketWidgetConfig configuration, CancellationToken cancellationToken);
}
