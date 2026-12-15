using System.Collections.Concurrent;
using System.Text.Json;
using GoldEx.Sdk.Common.Definitions;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Server.Infrastructure.Repositories.Abstractions;
using GoldEx.Server.Infrastructure.Services.Price;
using GoldEx.Server.Infrastructure.Specifications.Prices;
using GoldEx.Server.Infrastructure.Specifications.PriceUnits;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace GoldEx.Server.Application.Services;

[ScopedService]
internal sealed class MarketPriceHistoryService(
    IPriceRepository prices,
    IPriceUnitRepository priceUnits,
    IMarketPriceHistoryRepository history,
    TgjuMarketHistorySource source,
    IMemoryCache cache,
    ILogger<MarketPriceHistoryService> logger) : IMarketPriceHistoryService
{
    private static readonly ConcurrentDictionary<(PriceCatalog, bool), SemaphoreSlim> RefreshLocks = new();

    public async Task<MarketPriceHistoryResponse?> GetHistoryAsync(Guid priceId, MarketPricePeriod period,
        CancellationToken cancellationToken = default)
    {
        var price = await prices.Get(new PricesByIdSpecification(new PriceId(priceId)))
            .AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (price is null)
            return null;

        var defaultUnit = price.MarketType == MarketType.Ounce ? null : await priceUnits
            .Get(new PriceUnitsSetAsDefaultSpecification()).AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        var useTomans = defaultUnit?.UnitType == UnitType.TMN;
        var unit = price.MarketType == MarketType.Ounce ? "دلار آمریکا" : useTomans ? "تومان" : "ریال";
        var today = TgjuMarketHistorySource.TehranTime(DateTimeOffset.UtcNow).Date;
        var marketDate = DateOnly.FromDateTime(today);
        var symbol = TgjuMarketHistorySource.GetSymbol(price.PriceCatalog);
        if (symbol is null)
            return new(price.Title, unit, null, false, marketDate, []);

        var intraday = period == MarketPricePeriod.Today;
        var from = GetWindowStart(today, period);

        var unavailable = await RefreshAsync(price.PriceCatalog, symbol, intraday, marketDate, cancellationToken);
        var points = await history.GetAsync(price.PriceCatalog, intraday, from, today.AddDays(1), cancellationToken);
        points = SelectPoints(points, period);
        if (useTomans)
        {
            points = points.ConvertAll(p => p with
            {
                Open = p.Open / 10m, High = p.High / 10m, Low = p.Low / 10m, Close = p.Close / 10m
            });
        }

        return new(price.Title, unit, TgjuMarketHistorySource.HistoryUrl(symbol), unavailable, marketDate, points);
    }

    // Week and month represent trading sessions, not calendar days. Read enough of the
    // existing daily archive to include holidays without synthesizing missing candles.
    internal static DateTime GetWindowStart(DateTime today, MarketPricePeriod period) => period switch
    {
        MarketPricePeriod.Today => today.AddDays(-14),
        MarketPricePeriod.Week or MarketPricePeriod.Month => today.AddYears(-2),
        MarketPricePeriod.Year => today.AddYears(-1).AddDays(1),
        _ => throw new ArgumentOutOfRangeException(nameof(period))
    };

    internal static List<MarketPricePoint> SelectPoints(List<MarketPricePoint> ordered, MarketPricePeriod period) =>
        period switch
        {
            MarketPricePeriod.Week => ordered.TakeLast(7).ToList(),
            MarketPricePeriod.Month => ordered.TakeLast(30).ToList(),
            _ => ordered
        };

    private async Task<bool> RefreshAsync(PriceCatalog catalog, string symbol, bool intraday, DateOnly marketDate,
        CancellationToken cancellationToken)
    {
        var key = (nameof(MarketPriceHistoryService), catalog, intraday, marketDate);
        if (cache.TryGetValue(key, out bool unavailable))
            return unavailable;

        var gate = RefreshLocks.GetOrAdd((catalog, intraday), _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (cache.TryGetValue(key, out unavailable))
                return unavailable;

            IReadOnlyList<MarketPriceBar> bars;
            try
            {
                var now = TgjuMarketHistorySource.TehranTime(DateTimeOffset.UtcNow);
                bars = await source.FetchAsync(catalog, symbol, intraday, now, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested &&
                                      ex is HttpRequestException or OperationCanceledException or
                                          JsonException or FormatException or InvalidOperationException or KeyNotFoundException)
            {
                logger.LogWarning(ex, "TGJU history refresh failed for {Symbol} (intraday: {Intraday})", symbol, intraday);
                cache.Set(key, true, TimeSpan.FromSeconds(20));
                return true;
            }

            await history.UpsertAsync(bars, cancellationToken);
            cache.Set(key, false, intraday ? TimeSpan.FromMinutes(3) : TimeSpan.FromHours(1));
            return false;
        }
        finally
        {
            gate.Release();
        }
    }
}
