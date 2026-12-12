using GoldEx.Server.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.Definitions;
using GoldEx.Sdk.Server.Application.Abstractions;
using GoldEx.Sdk.Server.Application.Exceptions;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Application.Services.PriceProviders;
using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Server.Domain.PriceProviderMappingAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Server.Infrastructure.Services.Abstractions;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GoldEx.Tests.Server.Application.Services;

[TestFixture]
public sealed class StorePriceIntegrationTester
{
    private static readonly DateTime TickTime = new(2026, 12, 12, 12, 0, 0);
    private const string Gold = "طلای 18 عیار (گرم)";

    private static PriceResponse Tick(string title, decimal value, string unit = "ریال", MarketType market = MarketType.Gold) =>
        new(title, value, unit, TickTime, "", null, market);

    private static DbContextOptions<GoldExDbContext> Memory() =>
        new DbContextOptionsBuilder<GoldExDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;

    [Test]
    public void InstrumentAndUnitPolicyRejectWrongGoldAndAmbiguousQuotes()
    {
        var price = Price.Create(PriceCatalog.Geram18);
        Assert.That(PriceInstrumentPolicy.Matches(price, "طلای ۱۸ عیار / ۷۵۰"), Is.True);
        Assert.That(PriceInstrumentPolicy.Matches(price, "طلای 24 عیار"), Is.False);
        Assert.That(PriceInstrumentPolicy.Matches(price, "طلای 18 عیار دست دوم"), Is.False);
        Assert.That(ProviderQuotePolicy.Create(PriceProviderType.BrsApi, Gold, MarketType.Gold,
            [Tick(Gold, 100m, "تومان")])!.CurrentValue, Is.EqualTo(1000m));
        Assert.That(ProviderQuotePolicy.Create(PriceProviderType.BrsApi, Gold, MarketType.Gold,
            [Tick(Gold, 100m, "USD")]), Is.Null);
        Assert.That(ProviderQuotePolicy.Create(PriceProviderType.BrsApi, Gold, MarketType.Gold,
            [Tick(Gold, 100m), Tick(Gold, 200m)]), Is.Null);
        Assert.That(ProviderQuotePolicy.Create(PriceProviderType.BrsApi, Gold, MarketType.Gold,
            [Tick(Gold, 100m, market: MarketType.Coin)]), Is.Null);
    }

    [Test]
    public async Task TenantResolverUsesIndependentQuotesAndDoesNotMutateGlobal()
    {
        var context = new StoreContext();
        await using var db = new GoldExDbContext(Memory(), context);
        await VerifyResolverAsync(db, context);
    }

    [Test]
    [Platform("Win")]
    public async Task SqlMigrationAndTenantResolution()
    {
        var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "AGENTS.md"))) root = root.Parent;
        Assert.That(root, Is.Not.Null);
        var serverRoot = Path.Combine(root!.FullName, "src/App/Server/GoldEx.Server");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = "GoldEx.Server",
            EnvironmentName = "Development",
            ContentRootPath = serverRoot,
            WebRootPath = Path.Combine(serverRoot, "wwwroot")
        });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:GoldEx"] = $"Server=(localdb)\\MSSQLLocalDB;Database=GoldEx_StorePriceTest_{Guid.NewGuid():N};Integrated Security=True;TrustServerCertificate=True"
        });
        await using var app = builder.ConfigureServices();
        await using var scope = app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<StoreContext>();
        var db = scope.ServiceProvider.GetRequiredService<GoldExDbContext>();
        try
        {
            await db.Database.MigrateAsync();
            await VerifyResolverAsync(db, context);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task VerifyResolverAsync(GoldExDbContext db, StoreContext context)
    {
        var a = Store.Create("A", "price-a");
        var b = Store.Create("B", "price-b");
        var inherited = Store.Create("C", "price-c");
        var demo = Store.Create("D", "trial-price-test");
        var price = Price.Create(PriceCatalog.Geram18, PriceHistory.Create(1000m, TickTime, "", "ریال"));
        db.AddRange(a, b, inherited, demo, price);
        db.AddRange(StorePriceProviderOverride.Create(a.Id, price.Id, PriceProviderType.BrsApi, Gold),
            StorePriceProviderOverride.Create(b.Id, price.Id, PriceProviderType.Tjgu, Gold),
            StorePriceProviderOverride.Create(demo.Id, price.Id, PriceProviderType.BrsApi, Gold));
        await db.SaveChangesAsync();
        var writer = new ProviderQuoteStore(db);
        await writer.SaveAsync([ProviderPriceQuote.Create(PriceProviderType.BrsApi, Gold, MarketType.Gold, 2000m, TickTime, "ریال", ""),
            ProviderPriceQuote.Create(PriceProviderType.Tjgu, Gold, MarketType.Gold, 3000m, TickTime, "ریال", "")], default);
        db.ChangeTracker.Clear();
        var resolver = new EffectivePriceResolver(db, context);
        async Task<decimal?> Read(Store store)
        {
            context.SetStore(store.Id.Value, store.Slug);
            var detached = await db.Set<Price>().AsNoTracking().SingleAsync(p => p.Id == price.Id);
            await resolver.ApplyAsync([detached], default);
            return detached.PriceHistory?.CurrentValue;
        }
        Assert.That(await Read(a), Is.EqualTo(2000m));
        Assert.That(await Read(b), Is.EqualTo(3000m));
        Assert.That(await Read(inherited), Is.EqualTo(1000m));
        Assert.That(await Read(demo), Is.EqualTo(1000m));
        var global = await db.Set<Price>().AsNoTracking().SingleAsync(p => p.Id == price.Id);
        Assert.That(global.PriceHistory!.CurrentValue, Is.EqualTo(1000m));
        await writer.SaveAsync([ProviderPriceQuote.Create(PriceProviderType.BrsApi, Gold, MarketType.Gold, 999m, TickTime.AddMinutes(-1), "ریال", "")], default);
        Assert.That(await Read(a), Is.EqualTo(2000m));
        var setting = await db.Set<StorePriceProviderOverride>().IgnoreQueryFilters().SingleAsync(x => x.StoreId == a.Id);
        setting.SetProvider(PriceProviderType.Signal, Gold);
        await db.SaveChangesAsync();
        Assert.That(await Read(a), Is.Null, "Missing quote must not fall back to global or previous source.");
        db.Remove(setting);
        await db.SaveChangesAsync();
        Assert.That(await Read(a), Is.EqualTo(1000m));
        Assert.That(await Read(b), Is.EqualTo(3000m));
    }

    [Test]
    public async Task OwnerCannotManageOtherStoreOrDemoAndCanResetOwnOverride()
    {
        var context = new StoreContext();
        await using var db = new GoldExDbContext(Memory(), context);
        var a = Store.Create("A", "a");
        var b = Store.Create("B", "b");
        var demo = Store.Create("Demo", "trial-isolation");
        var price = Price.Create(PriceCatalog.Geram18, PriceHistory.Create(1000m, TickTime, "", "ریال"));
        var userId = Guid.NewGuid();
        context.SetStore(a.Id.Value, a.Slug);
        db.AddRange(a, b, demo, price, StoreUser.Create(a.Id, userId), StoreUser.Create(b.Id, userId),
            StoreUser.Create(demo.Id, userId), StorePriceProviderOverride.Create(a.Id, price.Id, PriceProviderType.BrsApi, Gold));
        await db.SaveChangesAsync();
        var user = new Mock<IUserContext>();
        user.Setup(x => x.GetUserId()).Returns(userId);
        user.Setup(x => x.IsAuthenticated()).Returns(true);
        user.Setup(x => x.IsInRole(BuiltinRoles.Owners)).Returns(true);
        var service = new StorePriceSettingsService(db, user.Object, context, new HttpContextAccessor(),
            null!, new ProviderQuoteStore(db), new EffectivePriceResolver(db, context), new NullPriceNotificationPublisher());
        Assert.That((await service.GetScopesAsync()).Select(x => x.StoreId), Is.EqualTo(new Guid?[] { a.Id.Value }));
        Assert.That((await service.GetAsync(a.Id.Value)).Single().IsOverride, Is.True);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetAsync(b.Id.Value));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.UpdateAsync(b.Id.Value, price.Id.Value, new(null, null)));
        await Assert.ThrowsAsync<FluentValidation.ValidationException>(() => service.UpdateAsync(a.Id.Value, price.Id.Value,
            new(PriceProviderType.BrsApi, "طلای 24 عیار")));
        await service.UpdateAsync(a.Id.Value, price.Id.Value, new(null, null));
        Assert.That((await service.GetAsync(a.Id.Value)).Single().IsOverride, Is.False);
        context.SetStore(demo.Id.Value, demo.Slug);
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetAsync(demo.Id.Value));
        user.Setup(x => x.IsInRole(BuiltinRoles.Administrators)).Returns(true);
        var scopes = await service.GetScopesAsync();
        Assert.That(scopes.Any(x => x.StoreId is null), Is.True);
        Assert.That(scopes.Any(x => x.StoreId == b.Id.Value), Is.True);
        Assert.That(scopes.Any(x => x.StoreId == demo.Id.Value), Is.False);
    }

    [Test]
    public async Task OverrideSaveValidatesProviderAndStoresQuoteAtomically()
    {
        var context = new StoreContext();
        await using var db = new GoldExDbContext(Memory(), context);
        var a = Store.Create("A", "a");
        var price = Price.Create(PriceCatalog.Geram18, PriceHistory.Create(1000m, TickTime, "", "ریال"));
        var userId = Guid.NewGuid();
        context.SetStore(a.Id.Value, a.Slug);
        db.AddRange(a, price, StoreUser.Create(a.Id, userId));
        await db.SaveChangesAsync();
        var user = new Mock<IUserContext>();
        user.Setup(x => x.GetUserId()).Returns(userId);
        user.Setup(x => x.IsAuthenticated()).Returns(true);
        user.Setup(x => x.IsInRole(BuiltinRoles.Owners)).Returns(true);
        var provider = new Mock<IBatchPriceProvider>();
        provider.Setup(x => x.FetchAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PriceResponse> { Tick(Gold, 2000m), Tick("طلای 24 عیار", 3000m) });
        var sp = new Mock<IServiceProvider>();
        sp.Setup(x => x.GetService(It.IsAny<Type>())).Returns(provider.Object);
        var registry = new PriceProviderRegistry(sp.Object, NullLogger<PriceProviderRegistry>.Instance);
        var publisher = new Mock<IPriceNotificationPublisher>();
        var service = new StorePriceSettingsService(db, user.Object, context, new HttpContextAccessor(),
            registry, new ProviderQuoteStore(db), new EffectivePriceResolver(db, context), publisher.Object);
        var options = await service.GetOptionsAsync(a.Id.Value, price.Id.Value, PriceProviderType.BrsApi);
        Assert.That(options.Select(x => x.Symbol), Is.EqualTo(new[] { Gold }));
        await service.UpdateAsync(a.Id.Value, price.Id.Value, new(PriceProviderType.BrsApi, Gold));
        var row = (await service.GetAsync(a.Id.Value)).Single();
        Assert.That(row.OverrideProviderType, Is.EqualTo(PriceProviderType.BrsApi));
        Assert.That(row.CurrentValue, Is.EqualTo(2000m));
        publisher.Verify(x => x.PublishStoreInvalidationsAsync(It.Is<IReadOnlyCollection<Guid>>(s => s.Count == 1 && s.Contains(a.Id.Value)), It.IsAny<CancellationToken>()), Times.Once);
        provider.Setup(x => x.FetchAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PriceResponse>());
        await Assert.ThrowsAsync<FluentValidation.ValidationException>(() => service.UpdateAsync(a.Id.Value, price.Id.Value, new(PriceProviderType.Tjgu, Gold)));
        Assert.That((await service.GetAsync(a.Id.Value)).Single().OverrideProviderType, Is.EqualTo(PriceProviderType.BrsApi));
    }
}
