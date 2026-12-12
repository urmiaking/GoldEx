using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Application.Services.PriceProviders;
using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Server.Domain.PriceProviderMappingAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Server.Infrastructure.Repositories.Abstractions;
using GoldEx.Server.Infrastructure.Specifications.PriceProviderMappings;
using GoldEx.Server.Infrastructure.Specifications.Prices;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GoldEx.Server.Application.Services;

[ScopedService]
internal class PriceUpdateOrchestrator(
    IPriceProviderMappingRepository mappingRepository,
    IPriceRepository priceRepository,
    PriceProviderRegistry providerRegistry,
    IServerPriceService priceService,
    ILogger<PriceUpdateOrchestrator> logger,
    GoldExDbContext db,
    ProviderQuoteStore quoteStore,
    IPriceNotificationPublisher notificationPublisher) : IPriceUpdateOrchestrator
{
    public async Task UpdateAllAsync(CancellationToken cancellationToken = default)
    {
        var defaults = await mappingRepository.Get(new PriceProviderMappingsDefaultSpecification())
            .AsNoTracking().ToListAsync(cancellationToken);
        var storeIds = await db.Set<Store>().AsNoTracking()
            .Where(s => s.IsActive && s.Slug != "demo" && !s.Slug.StartsWith("trial-"))
            .Select(s => s.Id).ToListAsync(cancellationToken);
        var overrides = await db.Set<StorePriceProviderOverride>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => storeIds.Contains(x.StoreId)).ToListAsync(cancellationToken);
        var choices = defaults.Select(x => (x.PriceId, x.ProviderType, x.ProviderSymbol, IsGlobal: true, StoreId: (StoreId?)null))
            .Concat(overrides.Select(x => (x.PriceId, x.ProviderType, x.ProviderSymbol, IsGlobal: false, StoreId: (StoreId?)x.StoreId)))
            .Where(x => x.ProviderType != PriceProviderType.Manual && !string.IsNullOrWhiteSpace(x.ProviderSymbol)).ToList();
        if (choices.Count == 0) return;

        var ids = choices.Select(x => x.PriceId).Distinct().ToList();
        var prices = await priceRepository.Get(new PricesByIdsSpecification(ids))
            .AsNoTracking().ToDictionaryAsync(p => p.Id, cancellationToken);
        var global = new List<PriceResponse>();
        var quotes = new Dictionary<(PriceProviderType, string), ProviderPriceQuote>();
        foreach (var group in choices.GroupBy(x => x.ProviderType))
        {
            var provider = providerRegistry.Resolve(group.Key);
            if (provider is null) continue;
            try
            {
                // One provider request for the union of global and tenant requirements.
                var symbols = group.Select(x => x.ProviderSymbol).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var ticks = await provider.FetchAsync(symbols, cancellationToken);
                foreach (var choice in group)
                {
                    if (!prices.TryGetValue(choice.PriceId, out var price)) continue;
                    if (choice.IsGlobal)
                    {
                        // Keep the existing global matching rules for legacy configured symbols.
                        var tick = ticks.FirstOrDefault(x => x.Title.Equals(choice.ProviderSymbol, StringComparison.OrdinalIgnoreCase))
                            ?? ticks.FirstOrDefault(x => x.Title.Contains(choice.ProviderSymbol, StringComparison.OrdinalIgnoreCase));
                        if (tick is not null && (tick.CurrentValue != 0 || price.MarketType == GoldEx.Sdk.Common.Definitions.MarketType.BubbleCoin))
                            global.Add(tick with { Title = price.Title, MarketType = price.MarketType });
                    }
                    var quote = ProviderQuotePolicy.Create(group.Key, choice.ProviderSymbol, price.MarketType, ticks);
                    if (quote is not null) quotes.TryAdd((quote.ProviderType, quote.NormalizedSymbol), quote);
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Price provider {ProviderType} failed; retaining previous rates.", group.Key);
            }
        }
        if (global.Count > 0) await priceService.AddOrUpdateAsync(global, cancellationToken);
        var changed = await quoteStore.SaveAsync(quotes.Values, cancellationToken);
        if (changed.Count > 0)
        {
            var affected = overrides.Where(x => changed.Contains((x.ProviderType,
                    ProviderPriceQuote.NormalizeSymbol(x.ProviderSymbol))))
                .Select(x => x.StoreId.Value).Distinct().ToArray();
            if (affected.Length > 0)
                await notificationPublisher.PublishStoreInvalidationsAsync(affected, cancellationToken);
        }
    }
}
