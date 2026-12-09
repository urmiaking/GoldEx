using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;

namespace GoldEx.Server.Infrastructure.Repositories.Abstractions;

public interface IMarketPriceHistoryRepository
{
    Task UpsertAsync(IReadOnlyList<MarketPriceBar> bars, CancellationToken cancellationToken);
    Task<List<MarketPricePoint>> GetAsync(PriceCatalog catalog, bool intraday, DateTime from, DateTime until, CancellationToken cancellationToken);
}
