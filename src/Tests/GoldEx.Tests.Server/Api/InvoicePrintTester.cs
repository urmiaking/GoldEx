using System.Net;
using GoldEx.Sdk.Server.Infrastructure.Specifications;
using GoldEx.Server.Application.Reporting;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Controllers;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.InvoicePaymentAggregate;
using GoldEx.Server.Domain.LedgerAccountAggregate;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Domain.TransactionAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Server.Infrastructure.Repositories.Abstractions;
using GoldEx.Shared.Constants;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace GoldEx.Tests.Server.Api;

[TestFixture]
public sealed class InvoicePrintTester
{
    [Test]
    public async Task LegacyQr_OriginalUrlRedirectsAnAnonymousBrowser()
    {
        var invoiceId = Guid.NewGuid();
        var storeId = Guid.NewGuid();
        var invoices = new Mock<IInvoicePrintService>(MockBehavior.Strict);
        invoices.Setup(x => x.FindLegacyQrStoreIdAsync(invoiceId, It.IsAny<CancellationToken>())).ReturnsAsync(storeId);
        invoices.Setup(x => x.GetActiveStoreSlugAsync(storeId, It.IsAny<CancellationToken>())).ReturnsAsync("store");

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddControllers().AddApplicationPart(typeof(InvoicePrintController).Assembly);
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        builder.Services.AddSingleton(invoices.Object);
        builder.Services.AddSingleton(Mock.Of<ISettingService>());
        builder.Services.AddScoped<StoreContext>();
        builder.Services.AddRateLimiter(options => options.AddFixedWindowLimiter(RateLimitPolicies.Vitrine, limiter =>
        {
            limiter.PermitLimit = 10;
            limiter.Window = TimeSpan.FromMinutes(1);
        }));

        await using var app = builder.Build();
        app.UseDeveloperExceptionPage();
        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();

        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(app.Urls.Single())
        };
        using var response = await client.GetAsync($"/api/invoices/{invoiceId}/download-pdf");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Found), await response.Content.ReadAsStringAsync());
        Assert.That(response.Headers.Location, Is.Not.Null);
        var customerUrl = new Uri(client.BaseAddress!, response.Headers.Location!);
        Assert.Multiple(() =>
        {
            Assert.That(customerUrl.Authority, Is.EqualTo(client.BaseAddress!.Authority));
            Assert.That(customerUrl.AbsolutePath, Does.StartWith("/invoices/shared/"));
            Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
        });
    }

    [Test]
    public async Task LegacyQr_RedirectsToTheOwningStoresCompleteInvoice()
    {
        var invoiceId = Guid.NewGuid();
        var ownerStoreId = Guid.NewGuid();
        var store = new StoreContext();
        store.SetStore(Guid.NewGuid(), "other-store");
        var date = new DateOnly(2026, 11, 29);
        var invoice = new InvoicePrintDocument(23, InvoiceType.Sell, TradeScale.Retail, date, null,
            new InvoicePrintParty("Customer", "09120000000", "Private address", "Private code"),
            "Toman", [], [],
            [new InvoicePrintPayment(date, PaymentType.InternalCash, PaymentSide.Receive, 10m, "Toman", 10m,
                "Private reference", null, null, null, null)],
            50m, 0m, 0m, 50m, 0m, 10m, 0m, 40m, null, null, new([], [], 0m),
            CustomerBalances: [new("Toman", 10m, 50m), new("Gold", -2m, -2m)]);

        var invoices = new Mock<IInvoicePrintService>(MockBehavior.Strict);
        invoices.Setup(x => x.FindLegacyQrStoreIdAsync(invoiceId, default)).ReturnsAsync(ownerStoreId);
        invoices.Setup(x => x.GetActiveStoreSlugAsync(ownerStoreId, default)).ReturnsAsync("owner-store");
        invoices.Setup(x => x.GetPrintDocumentAsync(invoiceId, default)).ReturnsAsync(() =>
        {
            Assert.That(store.StoreId, Is.EqualTo(ownerStoreId));
            return invoice;
        });
        var controller = CreateController(invoices.Object, store);

        var redirect = (RedirectToRouteHttpResult)await controller.LegacyQrAsync(invoiceId, default);
        Assert.That(redirect.RouteName, Is.EqualTo(nameof(InvoicePrintController.SharedPreviewAsync)));
        Assert.That(redirect.Permanent, Is.False);
        Assert.That(controller.Response.Headers["Referrer-Policy"].ToString(), Is.EqualTo("no-referrer"));

        var token = (string)redirect.RouteValues!["token"]!;
        var result = (RazorComponentResult)await controller.SharedPreviewAsync(token, default);
        var copy = (InvoicePrintDocument)result.Parameters["Invoice"]!;
        var privateResult = (RazorComponentResult)await controller.PreviewAsync(invoiceId, default);
        Assert.Multiple(() =>
        {
            Assert.That(copy, Is.EqualTo(invoice));
            Assert.That(copy, Is.EqualTo(privateResult.Parameters["Invoice"]));
            Assert.That(copy.Customer, Is.EqualTo(invoice.Customer));
            Assert.That(copy.Payments, Is.EqualTo(invoice.Payments));
            Assert.That(copy.CustomerBalances, Is.EqualTo(invoice.CustomerBalances));
            Assert.That(result.Parameters["IsShared"], Is.True);
            Assert.That(privateResult.Parameters["IsShared"], Is.False);
        });
        Assert.That(await controller.SharedPreviewAsync("invalid-token", default), Is.TypeOf<NotFound>());
    }

    [TestCase(null)]
    [TestCase("demo")]
    public async Task LegacyQr_RejectsInactiveOrDemoStores(string? slug)
    {
        var storeId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();
        var invoices = new Mock<IInvoicePrintService>(MockBehavior.Strict);
        invoices.Setup(x => x.FindLegacyQrStoreIdAsync(invoiceId, default)).ReturnsAsync(storeId);
        invoices.Setup(x => x.GetActiveStoreSlugAsync(storeId, default)).ReturnsAsync(slug);

        var result = await CreateController(invoices.Object, new StoreContext()).LegacyQrAsync(invoiceId, default);

        Assert.That(result, Is.TypeOf<NotFound>());
    }

    [Test]
    public async Task PrintLookups_UseTheStoreForInvoiceNumbersAndTheExactGuidForLegacyQr()
    {
        var options = new DbContextOptionsBuilder<GoldExDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var store = new StoreContext();
        await using var db = new GoldExDbContext(options, store);
        var legacyInvoice = Invoice.Create(23, null, null, InvoiceType.Sell, TradeScale.Retail,
            default, default, default, null, new(2026, 11, 29), null);
        var currentStoreId = Guid.NewGuid();
        var currentInvoice = Invoice.Create(23, null, null, InvoiceType.Sell, TradeScale.Retail,
            default, default, default, null, new(2026, 11, 29), null, new StoreId(currentStoreId));
        db.Set<Invoice>().AddRange(legacyInvoice, currentInvoice);
        await db.SaveChangesAsync();
        store.SetStore(currentStoreId, "current-store");

        var repository = new Mock<IInvoiceRepository>();
        repository.Setup(x => x.Get(It.IsAny<ISpecification<Invoice>>()))
            .Returns((ISpecification<Invoice> spec) => db.Set<Invoice>().Where(spec.Criteria!));
        var service = new InvoicePrintService(repository.Object, Mock.Of<ITransactionRepository>(), Mock.Of<IStoreRepository>());

        Assert.That(await service.FindInvoiceIdAsync(23, InvoiceType.Sell), Is.EqualTo(currentInvoice.Id.Value));
        Assert.That(await service.FindLegacyQrStoreIdAsync(legacyInvoice.Id.Value), Is.EqualTo(Guid.Empty));
        Assert.That(await service.FindLegacyQrStoreIdAsync(Guid.NewGuid()), Is.Null);
    }

    [Test]
    public async Task PrintBalances_KeepInvoiceRemainderSeparateFromLedgerAndExcludeUnrelatedLaterEntries()
    {
        var options = new DbContextOptionsBuilder<GoldExDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await VerifyPrintBalancesAsync(options);
    }

    [Test]
    [Platform("Win")]
    public async Task PrintBalances_ExecuteOnSqlServer()
    {
        var options = new DbContextOptionsBuilder<GoldExDbContext>()
            .UseSqlServer($"Server=(localdb)\\MSSQLLocalDB;Database=GoldEx_PrintBalanceTest_{Guid.NewGuid():N};Integrated Security=True;TrustServerCertificate=True")
            .Options;
        await using var db = new GoldExDbContext(options);
        try
        {
            await db.Database.EnsureCreatedAsync();
            await VerifyPrintBalancesAsync(options);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static async Task VerifyPrintBalancesAsync(DbContextOptions<GoldExDbContext> options)
    {
        var store = new StoreContext();
        store.SetStore(Guid.NewGuid(), "test");
        await using var db = new GoldExDbContext(options, store);
        var money = PriceUnit.Create("Toman", UnitType.TMN);
        var gold = PriceUnit.Create("Gold", UnitType.Gold18K);
        var customer = Customer.Create(CustomerType.RetailCustomer, "Customer", "", null, null, null, null);
        var ledger = LedgerAccount.CreateCustomerAccount("Cash", customer.Id, money.Id, LedgerAccountType.Asset);
        var goldLedger = LedgerAccount.CreateCustomerAccount("Gold", customer.Id, gold.Id, LedgerAccountType.Liability);
        var date = new DateOnly(2026, 11, 28);
        var invoice = Invoice.Create(1, 0.1m, null, InvoiceType.Sell, TradeScale.Retail,
            customer.Id, money.Id, money.Id, gold.Id, date, null);
        invoice.SetExtraCosts([InvoiceExtraCost.Create(50m, null, money.Id)]);
        var cutoff = date.ToDateTime(TimeOnly.FromTimeSpan(invoice.CreatedAt.TimeOfDay));
        var other = Invoice.Create(2, null, null, InvoiceType.Purchase, TradeScale.Retail,
            customer.Id, money.Id, money.Id, null, date.AddDays(1), null);
        var earlyPayment = InvoicePayment.Create(cutoff.AddDays(-1), PaymentType.InternalCash, PaymentSide.Receive,
            20m, null, null, invoice.Id, money.Id, null, null, null, null, null);
        var laterPayment = InvoicePayment.Create(cutoff.AddDays(2), PaymentType.InternalCash, PaymentSide.Receive,
            15m, null, null, invoice.Id, money.Id, null, null, null, null, null);
        var linkedTransfer = InvoicePayment.Create(cutoff.AddDays(3), PaymentType.CustomerTransfer, PaymentSide.Receive,
            3m, null, null, other.Id, money.Id, null, null, null, null, invoice.Id);
        invoice.SetPayments([earlyPayment, laterPayment]);
        db.AddRange(money, gold, customer, ledger, goldLedger, invoice, other, earlyPayment, laterPayment, linkedTransfer,
            Entry(ledger, money, 10m, TransactionType.Debit, cutoff.AddDays(-2)),
            Entry(goldLedger, gold, 2m, TransactionType.Credit, cutoff.AddDays(-2)),
            Entry(ledger, money, 50m, TransactionType.Debit, cutoff, invoice.Id),
            Entry(ledger, money, 100m, TransactionType.Debit, cutoff.AddTicks(1), invoice.Id),
            Entry(ledger, money, 100m, TransactionType.Credit, cutoff.AddTicks(2), invoice.Id),
            Entry(ledger, money, 500m, TransactionType.Debit, cutoff.AddDays(1), other.Id),
            PaymentEntry(earlyPayment, invoice.Id),
            PaymentEntry(laterPayment, invoice.Id),
            PaymentEntry(linkedTransfer, other.Id));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var repository = new Mock<IInvoiceRepository>();
        repository.Setup(x => x.Get(It.IsAny<ISpecification<Invoice>>()))
            .Returns((ISpecification<Invoice> spec) => db.Set<Invoice>().Where(spec.Criteria!));
        var journal = (ITransactionRepository)Activator.CreateInstance(
            typeof(GoldExDbContext).Assembly.GetType("GoldEx.Server.Infrastructure.Repositories.TransactionRepository")!, db)!;
        var service = new InvoicePrintService(repository.Object, journal, Mock.Of<IStoreRepository>());
        var document = await service.GetPrintDocumentAsync(invoice.Id.Value);

        Assert.That(document, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(document!.Remaining, Is.EqualTo(15m));
            Assert.That(document.SecondaryRemaining, Is.EqualTo(1.5m));
            Assert.That(document.CustomerBalances, Is.EqualTo(new InvoicePrintAccountBalance[]
            {
                new("Toman", 10m, 22m),
                new("Gold", -2m, -2m)
            }));
        });

        Transaction Entry(LedgerAccount account, PriceUnit unit, decimal amount, TransactionType type, DateTime posting, InvoiceId? id = null)
            => Transaction.CreateForManualEntry("Test", amount, null, Guid.NewGuid(), type, account.Id, unit.Id, id, null, posting);

        Transaction PaymentEntry(InvoicePayment payment, InvoiceId sourceId)
            => Transaction.CreateForInvoicePayment("Payment", payment.Amount, null, Guid.NewGuid(),
                TransactionType.Credit, ledger.Id, money.Id, sourceId, payment.Id, payment.PaymentDate);
    }

    private static InvoicePrintController CreateController(IInvoicePrintService invoices, StoreContext store)
    {
        var environment = Mock.Of<IWebHostEnvironment>(x => x.ContentRootPath == Path.GetTempPath());
        var http = new DefaultHttpContext();
        http.Request.Scheme = "https";
        return new InvoicePrintController(invoices, Mock.Of<ISettingService>(), store, environment,
            new EphemeralDataProtectionProvider())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            Url = Mock.Of<IUrlHelper>(x => x.RouteUrl(It.IsAny<UrlRouteContext>()) == "https://localhost/invoices/shared/test"),
        };
    }
}
