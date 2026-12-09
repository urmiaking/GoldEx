using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;

namespace GoldEx.Shared.Services.Abstractions;

public interface IMarketPriceHistoryService
{
    Task<MarketPriceHistoryResponse?> GetHistoryAsync(Guid priceId, MarketPricePeriod period, CancellationToken cancellationToken = default);
}
