using System.Data;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Server.Infrastructure.Repositories.Abstractions;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Server.Infrastructure.Repositories;

[ScopedService]
internal sealed class MarketPriceHistoryRepository(DbContextOptions<GoldExDbContext> options) : IMarketPriceHistoryRepository
{
    public async Task UpsertAsync(IReadOnlyList<MarketPriceBar> bars, CancellationToken cancellationToken)
    {
        if (bars.Count == 0)
            return;

        // Market archives are global provider data, including when a demo visitor opens a chart.
        await using var db = new GoldExDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var set = db.Set<MarketPriceBar>();
        var first = bars[0];
        var last = bars[^1];
        var existing = await set.Where(x => x.Catalog == first.Catalog && x.Intraday == first.Intraday &&
                                            x.At >= first.At && x.At <= last.At)
            .ToDictionaryAsync(x => x.At, cancellationToken);

        foreach (var bar in bars)
        {
            if (existing.TryGetValue(bar.At, out var current))
                current.Update(bar.Open, bar.High, bar.Low, bar.Close);
            else
                set.Add(bar);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<List<MarketPricePoint>> GetAsync(PriceCatalog catalog, bool intraday, DateTime from, DateTime until,
        CancellationToken cancellationToken)
    {
        await using var db = new GoldExDbContext(options);
        var query = db.Set<MarketPriceBar>().AsNoTracking()
            .Where(x => x.Catalog == catalog && x.Intraday == intraday && x.At >= from && x.At < until);

        if (intraday)
        {
            var latest = await query.OrderByDescending(x => x.At).Select(x => (DateTime?)x.At)
                .FirstOrDefaultAsync(cancellationToken);
            if (latest is null)
                return [];

            var day = latest.Value.Date;
            query = query.Where(x => x.At >= day && x.At < day.AddDays(1));
        }

        return await query.OrderBy(x => x.At)
            .Select(x => new MarketPricePoint(x.At, x.Open, x.High, x.Low, x.Close))
            .ToListAsync(cancellationToken);
    }
}
