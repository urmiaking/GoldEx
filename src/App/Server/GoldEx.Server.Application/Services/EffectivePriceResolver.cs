using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Server.Domain.PriceProviderMappingAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GoldEx.Server.Application.Services;

/// <summary>Resolves a detached catalog price against the explicitly selected store.</summary>
[ScopedService]
internal sealed class EffectivePriceResolver(GoldExDbContext db, IStoreContext? context = null,
    IHttpContextAccessor? http = null)
{
    public StoreId? StoreId
    {
        get
        {
            var request = http?.HttpContext;
            if (request is not null && request.User.Identity?.IsAuthenticated != true)
                return null;
            var id = request?.RequestServices.GetService<IStoreContext>()?.StoreId ?? context?.StoreId;
            return id.HasValue ? new StoreId(id.Value) : null;
        }
    }

    // Public storefront code supplies the verified store ID explicitly; public market boards use global prices.
    public async Task ApplyAsync(IEnumerable<Price?> detachedPrices, CancellationToken ct, StoreId? storeId = null)
    {
        var id = storeId ?? StoreId;
        if (!id.HasValue) return;
        var items = detachedPrices.OfType<Price>().ToArray();
        if (items.Length == 0) return;
        var ids = items.Select(p => p.Id).Distinct().ToArray();
        var store = await db.Set<Store>().AsNoTracking().SingleOrDefaultAsync(s => s.Id == id.Value && s.IsActive, ct);
        if (store is null || store.IsDemoStore) return;

        var choices = await db.Set<StorePriceProviderOverride>().AsNoTracking().IgnoreQueryFilters()
            .Where(x => x.StoreId == id.Value && ids.Contains(x.PriceId)).ToDictionaryAsync(x => x.PriceId, ct);
        if (choices.Count == 0) return;
        var types = choices.Values.Select(x => x.ProviderType).Distinct().ToArray();
        var symbols = choices.Values.Select(x => ProviderPriceQuote.NormalizeSymbol(x.ProviderSymbol)).Distinct().ToArray();
        var quotes = (await db.Set<ProviderPriceQuote>().AsNoTracking()
            .Where(x => types.Contains(x.ProviderType) && symbols.Contains(x.NormalizedSymbol)).ToListAsync(ct))
            .ToDictionary(x => (x.ProviderType, x.NormalizedSymbol));

        foreach (var item in items)
        {
            if (!choices.TryGetValue(item.Id, out var choice)) continue;
            var key = (choice.ProviderType, ProviderPriceQuote.NormalizeSymbol(choice.ProviderSymbol));
            // An unavailable override cannot silently use another provider's rate.
            item.CreatePriceHistory(quotes.TryGetValue(key, out var quote) && quote.MarketType == item.MarketType
                ? PriceHistory.Create(quote.CurrentValue, quote.LastUpdate, quote.DailyChangeRate, quote.Unit)
                : null);
        }
    }
}
