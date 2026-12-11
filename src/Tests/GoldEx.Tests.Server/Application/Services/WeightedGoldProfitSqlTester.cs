using GoldEx.Sdk.Server.Infrastructure.Common;
using GoldEx.Server.Application.Seeders;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.InventoryStockAggregate;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Domain.ProductAggregate;
using GoldEx.Server.Domain.TransactionAggregate;
using GoldEx.Server.Extensions;
using GoldEx.Server.Infrastructure;
using GoldEx.Server.Infrastructure.Repositories.Abstractions;
using GoldEx.Shared.Constants;
using GoldEx.Shared.DTOs.Invoices;
using GoldEx.Shared.DTOs.Products;
using GoldEx.Shared.DTOs.Reporting;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GoldEx.Tests.Server.Application.Services;

[TestFixture]
public sealed class WeightedGoldProfitSqlTester
{
    [Test]
    [Platform("Win")]
    public async Task TradeIn_AndResale_PostCorrectCostAndWeightedProfit()
    {
        var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "AGENTS.md")))
            root = root.Parent;
        Assert.That(root, Is.Not.Null);
        var serverRoot = Path.Combine(root!.FullName, "src/App/Server/GoldEx.Server");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = "GoldEx.Server", EnvironmentName = "Development",
            ContentRootPath = serverRoot, WebRootPath = Path.Combine(serverRoot, "wwwroot")
        });
        builder.Logging.ClearProviders();
        var database = "GoldEx_WeightedProfitTest_" + Guid.NewGuid().ToString("N");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:GoldEx"] = $"Server=(localdb)\\MSSQLLocalDB;Database={database};Integrated Security=True;TrustServerCertificate=True"
        });
        await using var app = builder.ConfigureServices();
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var store = services.GetRequiredService<StoreContext>();
        var storeId = Guid.NewGuid();
        store.SetStore(storeId, "weighted-profit-test");
        var db = services.GetRequiredService<GoldExDbContext>();
        try
        {
            await db.Database.MigrateAsync();
            var money = PriceUnit.Create("تومان", UnitType.TMN, true);
            var supplier = Customer.Create(CustomerType.RetailCustomer, "بنکدار", "0010000001", null, null, null, null, new(storeId));
            var customer = Customer.Create(CustomerType.RetailCustomer, "مشتری اول", "0010000002", null, null, null, null, new(storeId));
            var second = Customer.Create(CustomerType.RetailCustomer, "مشتری دوم", "0010000003", null, null, null, null, new(storeId));
            db.AddRange(money, supplier, customer, second);
            await db.SaveChangesAsync();
            await ActivatorUtilities.CreateInstance<LedgerAccountDbSeeder>(services).SeedAsync(new DbSeedContext());
            await ActivatorUtilities.CreateInstance<SettingsDbSeeder>(services).SeedAsync(new DbSeedContext());
            var service = services.GetRequiredService<IInvoiceService>();
            var reporting = services.GetRequiredService<IReportingService>();
            var stocks = services.GetRequiredService<IInventoryStockRepository>();
            var date = DateTime.Today.AddDays(-3);
            var bracelet = new ProductRequestDto(null, "دستبند", null, 10m, 0m, WageType.Percent,
                ProductType.Gold, 750m, GoldUnitType.Gram, null, null, null, null, null);
            InvoiceProductItemDto Item(ProductRequestDto p, decimal rate, decimal profit, decimal? cost = null)
                => new(null, rate, profit, 0, cost, null, null, null, money.Id.Value, false, 1, 10m, 0, WageType.Percent, p);
            InvoiceRequestDto Request(long number, DateTime day, InvoiceType type, Guid customerId,
                InvoiceProductItemDto item, List<InvoiceUsedProductDto>? used = null)
                => new(null, number, day, null, type, TradeScale.Retail, money.Id.Value, null, null, null,
                    customerId, [item], [], [], [], [], [], used ?? []);
            var buyId = await service.CreateAsync(Request(1, date, InvoiceType.Purchase, supplier.Id.Value, Item(bracelet, 1000m, 0m, 10000m)));
            var buy = await db.Set<Invoice>().SingleAsync(i => i.Id == new InvoiceId(buyId));
            var braceletId = buy.ProductItems.Single().ProductId;
            var braceletProduct = await db.Set<Product>().SingleAsync(p => p.Id == braceletId);
            var tradeIn = new InvoiceUsedProductDto(null, "گردنبند", 10m, 1000m, null, 750m, 10m, 1, false, ProductType.UsedGold, GoldUnitType.Gram);
            var saleId = await service.CreateAsync(Request(1, date.AddDays(1), InvoiceType.Sell, customer.Id.Value,
                Item(bracelet with { Id = braceletId.Value, Barcode = braceletProduct.Barcode, Wage = 7m }, 1000m, 7m), [tradeIn]));
            db.ChangeTracker.Clear();
            var sale = await db.Set<Invoice>().SingleAsync(i => i.Id == new InvoiceId(saleId));
            var received = sale.UsedProducts.Single();
            var necklaceId = received.ProductId!.Value;
            Assert.That(received.FinenessAtPurchase, Is.EqualTo(750m));
            Assert.That(received.ItemFinalAmount, Is.EqualTo(10000m * 740m / 750m).Within(0.000001m));
            Assert.That(sale.TotalUnpaidAmount, Is.EqualTo(11449m - 10000m * 740m / 750m).Within(0.000001m));
            Assert.That(await stocks.GetQuantityAsync(braceletId), Is.Zero);
            Assert.That(await stocks.GetQuantityAsync(necklaceId), Is.EqualTo(10m));
            var before = await reporting.GetUsedGoldHiddenProfitAsync(new(null, null, null, null));
            Assert.That(before.Single().Disposition, Is.EqualTo("موجود در انبار"));

            var necklace = await db.Set<Product>().SingleAsync(p => p.Id == necklaceId);
            var resaleId = await service.CreateAsync(Request(2, date.AddDays(2), InvoiceType.Sell, second.Id.Value,
                Item(bracelet with { Id = necklace.Id.Value, Barcode = necklace.Barcode, Name = necklace.Name, Wage = 0m }, 1200m, 3m)));
            db.ChangeTracker.Clear();
            Assert.That(await stocks.GetQuantityAsync(necklaceId), Is.Zero);
            var cogs = await db.Set<Transaction>().Where(t => t.InvoiceId == new InvoiceId(resaleId) &&
                t.TransactionType == TransactionType.Debit && t.LedgerAccount!.Title == SystemLedgerAccounts.CostOfGoodsSold)
                .SumAsync(t => t.BaseCurrencyAmount);
            Assert.That(cogs, Is.EqualTo(10000m * 740m / 750m).Within(0.000001m));
            Assert.That(await db.Set<Transaction>().SumAsync(t => t.TransactionType == TransactionType.Debit
                ? t.BaseCurrencyAmount : -t.BaseCurrencyAmount), Is.Zero.Within(0.000001m));
            var report = await reporting.GetProfitAnalysisAsync(new ProfitAnalysisRpRequest(date, date.AddDays(3)));
            Assert.That(report.CalculatedCount, Is.EqualTo(2));
            Assert.That(report.WeightedCount, Is.EqualTo(2));
            Assert.That(report.ProfitWeight, Is.EqualTo(1.882333333333333333333333333m).Within(0.000001m));
            Assert.That(report.Items.Single(r => r.IsUsedAcquisition).PurchaseInvoiceId, Is.EqualTo(saleId));
            var hidden = (await reporting.GetUsedGoldHiddenProfitAsync(new(null, null, null, null))).Single();
            Assert.That(hidden.Disposition, Is.EqualTo("فروخته‌شده"));
            Assert.That(hidden.SoldShare, Is.EqualTo(1m));
            Assert.That(hidden.HiddenProfitWeight, Is.EqualTo(10m / 75m).Within(0.000001m));
            Assert.That(report.WeightedTrend.Sum(x => x.ProfitWeight), Is.EqualTo(report.ProfitWeight));
            await Assert.ThrowsAsync<FluentValidation.ValidationException>(async () => await service.DeleteAsync(saleId));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}