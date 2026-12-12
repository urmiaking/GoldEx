using System.Data;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Server.Domain.PriceProviderMappingAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Server.Application.Services;

[ScopedService]
internal sealed class ProviderQuoteStore(GoldExDbContext db)
{
    public async Task<HashSet<(PriceProviderType, string)>> SaveAsync(
        IEnumerable<ProviderPriceQuote> quotes, CancellationToken ct)
    {
        var batch = quotes.ToList();
        var changed = new HashSet<(PriceProviderType, string)>();
        if (batch.Count == 0) return changed;
        // Serializable protects concurrent insert/update of the shared key. On contention the worker retries.
        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var types = batch.Select(x => x.ProviderType).Distinct().ToArray();
        var symbols = batch.Select(x => x.NormalizedSymbol).Distinct().ToArray();
        var existing = (await db.Set<ProviderPriceQuote>()
            .Where(x => types.Contains(x.ProviderType) && symbols.Contains(x.NormalizedSymbol))
            .ToListAsync(ct)).ToDictionary(x => (x.ProviderType, x.NormalizedSymbol));
        foreach (var quote in batch)
        {
            var key = (quote.ProviderType, quote.NormalizedSymbol);
            if (existing.TryGetValue(key, out var old))
            {
                if (old.MarketType == quote.MarketType &&
                    old.TryUpdate(quote.CurrentValue, quote.LastUpdate, quote.Unit, quote.DailyChangeRate))
                    changed.Add(key);
            }
            else
            {
                db.Add(quote);
                existing.Add(key, quote);
                changed.Add(key);
            }
        }
        if (changed.Count > 0) await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return changed;
    }
}
