using System.Data;
using FluentValidation;
using FluentValidation.Results;
using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Sdk.Common.Exceptions;
using GoldEx.Sdk.Server.Application.Abstractions;
using GoldEx.Sdk.Server.Application.Exceptions;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Application.Services.PriceProviders;
using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Server.Domain.PriceProviderMappingAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Constants;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GoldEx.Server.Application.Services;

[ScopedService]
internal sealed class StorePriceSettingsService(
    GoldExDbContext db, IUserContext user, IStoreContext storeContext,
    IHttpContextAccessor http, PriceProviderRegistry providers, ProviderQuoteStore quotes,
    EffectivePriceResolver effectivePrices, IPriceNotificationPublisher publisher) : IStorePriceSettingsService
{
    private Guid? ActiveStoreId => http.HttpContext?.RequestServices.GetService<IStoreContext>()?.StoreId ?? storeContext.StoreId;
    private bool IsAdmin => user.IsInRole(BuiltinRoles.Administrators);

    private Guid RequireManager()
    {
        if (!user.IsAuthenticated() || DemoAccess.IsDemo(http.HttpContext?.User) ||
            (!IsAdmin && !user.IsInRole(BuiltinRoles.Owners)))
            throw new ForbiddenException("دسترسی به تنظیمات نرخ مجاز نیست.");
        return user.GetUserId() ?? throw new ForbiddenException("دسترسی به تنظیمات نرخ مجاز نیست.");
    }

    private async Task<Store> RequireStoreAsync(Guid storeId, CancellationToken ct)
    {
        var userId = RequireManager();
        var id = new StoreId(storeId);
        if (!IsAdmin && (ActiveStoreId != storeId ||
            !await db.Set<StoreUser>().AnyAsync(x => x.StoreId == id && x.UserId == userId, ct)))
            throw new ForbiddenException("فقط منابع قیمت فروشگاه فعال خود را می‌توانید تغییر دهید.");
        var store = await db.Set<Store>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (store is null || store.IsDemoStore)
            throw new ForbiddenException("تنظیمات اختصاصی برای این فروشگاه در دسترس نیست.");
        return store;
    }

    public async Task<List<PriceSettingsScopeDto>> GetScopesAsync(CancellationToken ct = default)
    {
        RequireManager();
        if (IsAdmin)
        {
            var stores = await db.Set<Store>().AsNoTracking()
                .Where(x => x.IsActive && x.Slug != "demo" && !x.Slug.StartsWith("trial-"))
                .OrderBy(x => x.Name).ToListAsync(ct);
            return [new(null, "پیش‌فرض تمام فروشگاه‌ها", false),
                .. stores.Select(s => new PriceSettingsScopeDto(s.Id.Value, s.Name, s.Id.Value == ActiveStoreId))];
        }
        if (ActiveStoreId is not { } current) throw new ForbiddenException("فروشگاه فعال یافت نشد.");
        var store = await RequireStoreAsync(current, ct);
        return [new(store.Id.Value, store.Name, true)];
    }

    public async Task<List<StorePriceSettingDto>> GetAsync(Guid storeId, CancellationToken ct = default)
    {
        var store = await RequireStoreAsync(storeId, ct);
        var prices = await db.Set<Price>().AsNoTracking().OrderBy(x => x.MarketType).ThenBy(x => x.Title).ToListAsync(ct);
        var defaults = await db.Set<PriceProviderMapping>().AsNoTracking().ToDictionaryAsync(x => x.PriceId, ct);
        var overrides = await db.Set<StorePriceProviderOverride>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.StoreId == store.Id).ToDictionaryAsync(x => x.PriceId, ct);
        await effectivePrices.ApplyAsync(prices, ct, store.Id);
        return prices.Select(p =>
        {
            defaults.TryGetValue(p.Id, out var global);
            overrides.TryGetValue(p.Id, out var choice);
            return new StorePriceSettingDto(new PriceSettingDto(p.Id.Value, p.Title, p.MarketType, p.IsActive,
                p.IsPinned, global?.ProviderType, global?.ProviderSymbol, global?.IsEnabled),
                choice?.ProviderType, choice?.ProviderSymbol, p.PriceHistory?.CurrentValue,
                p.PriceHistory?.Unit, p.PriceHistory?.LastUpdate);
        }).ToList();
    }

    public async Task<List<StorePriceProviderOptionDto>> GetOptionsAsync(Guid storeId, Guid priceId,
        PriceProviderType providerType, CancellationToken ct = default)
    {
        await RequireStoreAsync(storeId, ct);
        var id = new PriceId(priceId);
        var price = await db.Set<Price>().AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("نماد یافت نشد.");
        if (!Enum.IsDefined(providerType) || providerType == PriceProviderType.Manual) return [];
        var provider = providers.Resolve(providerType);
        if (provider is null) return [];
        var ticks = await provider.FetchAsync([], ct);
        return ticks.Where(t => t.MarketType == price.MarketType && PriceInstrumentPolicy.Matches(price, t.Title))
            .Select(t => t.Title).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(symbol => (Symbol: symbol, Quote: ProviderQuotePolicy.Create(providerType, symbol, price.MarketType, ticks)))
            .Where(x => x.Quote is not null)
            .Select(x => new StorePriceProviderOptionDto(x.Symbol, x.Quote!.CurrentValue, x.Quote.Unit, x.Quote.LastUpdate))
            .OrderBy(x => x.Symbol).ToList();
    }

    public async Task UpdateAsync(Guid storeId, Guid priceId, UpdateStorePriceProviderRequest request, CancellationToken ct = default)
    {
        var store = await RequireStoreAsync(storeId, ct);
        var id = new PriceId(priceId);
        var price = await db.Set<Price>().AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException("نماد یافت نشد.");
        ProviderPriceQuote? quote = null;
        var affected = new HashSet<Guid> { storeId };
        if (request.ProviderType is { } type)
        {
            if (!Enum.IsDefined(type) || type == PriceProviderType.Manual || string.IsNullOrWhiteSpace(request.ProviderSymbol)
                || request.ProviderSymbol.Trim().Length > 150)
                throw Invalid("سرویس‌دهنده و نماد معتبر انتخاب کنید.");
            var symbol = request.ProviderSymbol.Trim();
            // Canonical labels and explicitly reviewed aliases prevent accidental selection of a different instrument.
            if (!PriceInstrumentPolicy.Matches(price, symbol))
                throw Invalid("نماد انتخاب‌شده با ابزار مالی موردنظر مطابقت ندارد.");
            var provider = providers.Resolve(type) ?? throw Invalid("سرویس‌دهنده معتبر نیست.");
            var ticks = await provider.FetchAsync([symbol], ct);
            quote = ProviderQuotePolicy.Create(type, symbol, price.MarketType, ticks)
                ?? throw Invalid("نرخ معتبر و هم‌واحد از این سرویس‌دهنده دریافت نشد. تنظیمات تغییر نکرد.");
        }

        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        // Recheck target after the external provider call; the store may have been disabled.
        await RequireStoreAsync(storeId, ct);
        var existing = await db.Set<StorePriceProviderOverride>().IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.StoreId == store.Id && x.PriceId == id, ct);
        if (quote is null)
        {
            if (existing is not null) db.Remove(existing);
        }
        else
        {
            var changed = await quotes.SaveAsync([quote], ct);
            if (changed.Count > 0)
            {
                var subscribers = await db.Set<StorePriceProviderOverride>().IgnoreQueryFilters().AsNoTracking()
                    .Where(x => x.ProviderType == quote.ProviderType).ToListAsync(ct);
                affected.UnionWith(subscribers.Where(x => ProviderPriceQuote.NormalizeSymbol(x.ProviderSymbol) == quote.NormalizedSymbol)
                    .Select(x => x.StoreId.Value));
            }
            var persisted = await db.Set<ProviderPriceQuote>().AsNoTracking().SingleOrDefaultAsync(x =>
                x.ProviderType == quote.ProviderType && x.NormalizedSymbol == quote.NormalizedSymbol, ct);
            if (persisted is null || persisted.MarketType != price.MarketType)
                throw Invalid("نماد ارائه‌دهنده مبهم است.");
            if (existing is null)
                db.Add(StorePriceProviderOverride.Create(store.Id, id, quote.ProviderType, request.ProviderSymbol!.Trim()));
            else existing.SetProvider(quote.ProviderType, request.ProviderSymbol!.Trim());
        }
        await db.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        await publisher.PublishStoreInvalidationsAsync(affected.ToArray(), ct);
    }

    private static ValidationException Invalid(string message) => new([new ValidationFailure("ProviderSymbol", message)]);
}
