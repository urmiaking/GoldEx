using GoldEx.Server.Application.Reporting;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Controllers;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Shared.Constants;
using GoldEx.Shared.DTOs.MoltenGold;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Moq;
using System.Security.Claims;

namespace GoldEx.Tests.Server.Api;

[TestFixture]
public sealed class MoltenGoldReceiptTester
{
    [Test]
    public async Task Share_UsesProtectedStoreAndTradeAndReadsCurrentBalanceEveryTime()
    {
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var trade = Guid.NewGuid();
        var store = new StoreContext();
        store.SetStore(owner, "owner");
        var provider = new EphemeralDataProtectionProvider();
        var receipts = new Mock<IMoltenGoldReceiptService>(MockBehavior.Strict);
        var invoices = new Mock<IInvoicePrintService>(MockBehavior.Strict);
        var unit = new PriceUnitId(Guid.NewGuid());
        decimal current = 100m;
        bool exists = true;
        var template = new MoltenGoldReceiptDocument(trade, InvoiceType.Sell, true, DateTime.Now,
            new InvoicePrintParty("Customer", null, null, null), 10m, 750m, MoltenGoldRateBasis.Gram,
            100m, 100m, 0m, null, 1000m, 1000m, 10m, 10m, [], []);
        receipts.Setup(x => x.GetReceiptAsync(trade, default)).ReturnsAsync(() =>
            store.StoreId == owner && exists
                ? template with { CustomerBalances = [new(unit, "Toman", UnitType.TMN, 10m, 100m, current)] }
                : null);
        invoices.Setup(x => x.GetActiveStoreSlugAsync(owner, default)).ReturnsAsync("owner");
        var controller = CreateController(receipts.Object, invoices.Object, store, provider);
        var preview = (RazorComponentResult)await controller.PreviewAsync(trade, default);
        var url = (string)preview.Parameters["ShareUrl"]!;
        var token = new Uri(url).Segments.Last();
        Assert.Multiple(() =>
        {
            Assert.That(token, Is.Not.EqualTo(trade.ToString()));
            Assert.That(preview.Parameters["QrImage"], Does.StartWith("data:image/svg+xml;base64,"));
            Assert.That(preview.Parameters["IsShared"], Is.False);
        });

        store.SetStore(other, "other");
        Assert.That(await controller.PreviewAsync(trade, default), Is.TypeOf<NotFound>());
        current = 125m;
        var online = (RazorComponentResult)await controller.SharedMoltenGoldReceiptAsync(token, default);
        var receipt = (MoltenGoldReceiptDocument)online.Parameters["Receipt"]!;
        Assert.Multiple(() =>
        {
            Assert.That(store.StoreId, Is.EqualTo(owner));
            Assert.That(receipt.Id, Is.EqualTo(trade));
            Assert.That(receipt.CustomerBalances.Single().AfterDocument, Is.EqualTo(100m));
            Assert.That(receipt.CustomerBalances.Single().Final, Is.EqualTo(125m));
            Assert.That(online.Parameters["IsShared"], Is.True);
            Assert.That(controller.Response.Headers["Referrer-Policy"].ToString(), Is.EqualTo("no-referrer"));
        });
        current = -35m;
        var second = (RazorComponentResult)await controller.SharedMoltenGoldReceiptAsync(token, default);
        Assert.That(((MoltenGoldReceiptDocument)second.Parameters["Receipt"]!).CustomerBalances.Single().Final, Is.EqualTo(-35m));

        var wrongPurpose = WebEncoders.Base64UrlEncode(provider.CreateProtector("GoldEx.InvoicePrint.Share.v1").Protect(new byte[32]));
        Assert.That(await controller.SharedMoltenGoldReceiptAsync(wrongPurpose, default), Is.TypeOf<NotFound>());
        Assert.That(await controller.SharedMoltenGoldReceiptAsync("invalid-token", default), Is.TypeOf<NotFound>());
        Assert.That(await controller.SharedMoltenGoldReceiptAsync(trade.ToString(), default), Is.TypeOf<NotFound>());
        exists = false;
        Assert.That(await controller.SharedMoltenGoldReceiptAsync(token, default), Is.TypeOf<NotFound>());
        invoices.Setup(x => x.GetActiveStoreSlugAsync(owner, default)).ReturnsAsync((string?)null);
        Assert.That(await controller.SharedMoltenGoldReceiptAsync(token, default), Is.TypeOf<NotFound>());
        invoices.Setup(x => x.GetActiveStoreSlugAsync(owner, default)).ReturnsAsync("demo");
        Assert.That(await controller.SharedMoltenGoldReceiptAsync(token, default), Is.TypeOf<NotFound>());
    }

    [Test]
    public async Task Demo_CannotIssueOrReadPublicQr()
    {
        var store = new StoreContext();
        store.SetStore(Guid.NewGuid(), "demo");
        var trade = Guid.NewGuid();
        var receipts = new Mock<IMoltenGoldReceiptService>();
        receipts.Setup(x => x.GetReceiptAsync(trade, default)).ReturnsAsync(new MoltenGoldReceiptDocument(
            trade, InvoiceType.Purchase, true, DateTime.Now, new InvoicePrintParty("Demo", null, null, null),
            1m, 750m, MoltenGoldRateBasis.Gram, 100m, 100m, 0m, null, 100m, 100m, 1m, 1m, [], []));
        var controller = CreateController(receipts.Object, Mock.Of<IInvoicePrintService>(), store, new EphemeralDataProtectionProvider());
        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, DemoAccess.Role)], "test"));
        var preview = (RazorComponentResult)await controller.PreviewAsync(trade, default);
        Assert.That(preview.Parameters["ShareUrl"], Is.Null);
        Assert.That(preview.Parameters["QrImage"], Is.Null);
        Assert.That(await controller.SharedMoltenGoldReceiptAsync("test", default), Is.TypeOf<NotFound>());
    }

    private static MoltenGoldReceiptController CreateController(IMoltenGoldReceiptService receipts,
        IInvoicePrintService invoices, StoreContext store, IDataProtectionProvider provider)
    {
        var http = new DefaultHttpContext();
        http.Request.Scheme = "https";
        var urls = new Mock<IUrlHelper>();
        urls.Setup(x => x.RouteUrl(It.IsAny<UrlRouteContext>())).Returns((UrlRouteContext route) =>
        {
            var token = new Microsoft.AspNetCore.Routing.RouteValueDictionary(route.Values)["token"];
            return $"https://localhost/invoices/shared/molten-gold/{token}";
        });
        return new MoltenGoldReceiptController(receipts, invoices, Mock.Of<ISettingService>(), store,
            Mock.Of<IWebHostEnvironment>(x => x.ContentRootPath == Path.GetTempPath()), provider)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            Url = urls.Object
        };
    }
}
