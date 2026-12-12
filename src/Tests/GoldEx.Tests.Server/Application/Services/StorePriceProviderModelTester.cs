using System;
using System.Threading.Tasks;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Server.Domain.PriceProviderMappingAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Enums;
using GoldEx.Sdk.Common.Definitions;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace GoldEx.Tests.Server.Application.Services;

[TestFixture]
public class StorePriceProviderModelTester
{
    [Test]
    public void QuoteRejectsInvalidRatesAndOlderUpdates()
    {
        var now = new DateTime(2026, 12, 12, 12, 0, 0);
        var quote = ProviderPriceQuote.Create(PriceProviderType.BrsApi, " gold ", default(MarketType), 123m, now, "IRR", "");
        Assert.That(quote.NormalizedSymbol, Is.EqualTo("GOLD"));
        Assert.That(quote.TryUpdate(99m, now.AddMinutes(-1), "IRR", ""), Is.False);
        Assert.That(quote.CurrentValue, Is.EqualTo(123m));
        Assert.Throws<ArgumentOutOfRangeException>(() => quote.TryUpdate(0m, now, "IRR", ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => ProviderPriceQuote.ValidateProvider(PriceProviderType.Manual));
    }

    [Test]
    public async Task OverridesAreFilteredByStoreAndQuotesAreGlobal()
    {
        var options = new DbContextOptionsBuilder<GoldExDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var context = new StoreContext();
        var a = new StoreId(Guid.NewGuid());
        var b = new StoreId(Guid.NewGuid());
        var price = new PriceId(Guid.NewGuid());
        context.SetStore(a.Value, "a");
        await using (var db = new GoldExDbContext(options, context))
        {
            db.Add(StorePriceProviderOverride.Create(new StoreId(Guid.Empty), price, PriceProviderType.Signal, "gold"));
            db.Add(StorePriceProviderOverride.Create(a, price, PriceProviderType.BrsApi, "gold"));
            db.Add(StorePriceProviderOverride.Create(b, price, PriceProviderType.Tjgu, "gold"));
            db.Add(ProviderPriceQuote.Create(PriceProviderType.BrsApi, "gold", default(MarketType), 100m, DateTime.UtcNow, "IRR", ""));
            db.Add(ProviderPriceQuote.Create(PriceProviderType.Tjgu, "gold", default(MarketType), 200m, DateTime.UtcNow, "IRR", ""));
            await db.SaveChangesAsync();
            Assert.That((await db.Set<StorePriceProviderOverride>().SingleAsync()).ProviderType, Is.EqualTo(PriceProviderType.BrsApi));
            context.SetStore(b.Value, "b");
            Assert.That((await db.Set<StorePriceProviderOverride>().SingleAsync()).ProviderType, Is.EqualTo(PriceProviderType.Tjgu));
            context.SetStore(Guid.Empty, "default");
            Assert.That((await db.Set<StorePriceProviderOverride>().SingleAsync()).ProviderType, Is.EqualTo(PriceProviderType.Signal));
            Assert.That(await db.Set<ProviderPriceQuote>().CountAsync(), Is.EqualTo(2));
        }
    }
}
