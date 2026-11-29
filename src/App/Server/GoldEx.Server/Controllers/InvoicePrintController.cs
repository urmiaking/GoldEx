using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.Extensions;
using GoldEx.Server.Common.Authorization;
using GoldEx.Shared.Enums;
using GoldEx.Server.Application.Reporting;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Application.Utilities;
using GoldEx.Server.Components.Invoices;
using GoldEx.Shared.Constants;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Net.Codecrete.QrCodeGenerator;
using System.Security.Cryptography;
using System.Text;

namespace GoldEx.Server.Controllers;

[Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}, Demo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InvoicePrintController(
    IInvoicePrintService invoices,
    ISettingService settings,
    StoreContext store,
    IWebHostEnvironment environment,
    IDataProtectionProvider dataProtection) : ControllerBase
{
    private const int GuidLength = 16;
    private readonly IDataProtector _shareProtector = dataProtection.CreateProtector("GoldEx.InvoicePrint.Share.v1");

    [HttpGet(ClientRoutes.Invoices.PrintPreview)]
    [DemoRead]
    public async Task<IResult> PreviewAsync(Guid id, CancellationToken cancellationToken)
    {
        if (store.StoreId is not { } storeId)
            return Results.Forbid();

        var invoice = await invoices.GetPrintDocumentAsync(id, includePreviousBalance: true, cancellationToken);
        if (invoice is null)
            return Results.NotFound();

        if (DemoAccess.IsDemo(User))
            return await RenderPreviewAsync(invoice, null, isShared: false, cancellationToken);

        return await RenderPreviewAsync(invoice, CreateShareToken(storeId, id), isShared: false, cancellationToken);
    }

    [HttpGet(ClientRoutes.Invoices.LegacyViewer)]
    [DemoRead]
    public async Task<IResult> LegacyViewerAsync(long number, string invoiceType, CancellationToken cancellationToken)
    {
        if (store.StoreId is null || number <= 0
            || !Enum.TryParse<InvoiceType>(invoiceType, true, out var type) || !Enum.IsDefined(type))
            return Results.NotFound();

        var id = await invoices.FindInvoiceIdAsync(number, type, cancellationToken);
        return id is { } invoiceId
            ? Results.LocalRedirect(ClientRoutes.Invoices.PrintPreview.FormatRoute(new { id = invoiceId }))
            : Results.NotFound();
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Vitrine)]
    [HttpGet(ApiRoutes.Invoices.Base + "/" + ApiRoutes.Invoices.LegacyPrintQr, Name = nameof(LegacyQrAsync))]
    public async Task<IResult> LegacyQrAsync(Guid id, CancellationToken cancellationToken)
    {
        if (id == Guid.Empty || await invoices.FindLegacyQrStoreIdAsync(id, cancellationToken) is not { } storeId)
            return Results.NotFound();

        var slug = await invoices.GetActiveStoreSlugAsync(storeId, cancellationToken);
        if (slug is null or "demo")
            return Results.NotFound();

        Response.Headers["Referrer-Policy"] = "no-referrer";
        return Results.RedirectToRoute(nameof(SharedPreviewAsync), new { token = CreateShareToken(storeId, id) });
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Vitrine)]
    [HttpGet(ClientRoutes.Invoices.SharedPrint, Name = nameof(SharedPreviewAsync))]
    public async Task<IResult> SharedPreviewAsync(string token, CancellationToken cancellationToken)
    {
        if (ReadShareToken(token) is not { } share)
            return Results.NotFound();

        var storeSlug = await invoices.GetActiveStoreSlugAsync(share.StoreId, cancellationToken);
        if (storeSlug is null)
            return Results.NotFound();

        store.SetStore(share.StoreId, storeSlug);
        var invoice = await invoices.GetPrintDocumentAsync(share.InvoiceId, includePreviousBalance: false, cancellationToken);
        if (invoice is null)
            return Results.NotFound();

        var customerCopy = invoice with
        {
            Customer = new InvoicePrintParty(invoice.Customer.Name, null, null),
            CustomerBalances = null,
            Payments = invoice.Payments.Select(payment => payment with { Reference = null }).ToArray(),
        };
        return await RenderPreviewAsync(customerCopy, token, isShared: true, cancellationToken);
    }

    private string CreateShareToken(Guid storeId, Guid invoiceId)
    {
        var payload = new byte[2 * GuidLength];
        storeId.TryWriteBytes(payload.AsSpan(0, GuidLength));
        invoiceId.TryWriteBytes(payload.AsSpan(GuidLength));
        return WebEncoders.Base64UrlEncode(_shareProtector.Protect(payload));
    }

    private (Guid StoreId, Guid InvoiceId)? ReadShareToken(string token)
    {
        if (token.Length > 256)
            return null;

        try
        {
            var payload = _shareProtector.Unprotect(WebEncoders.Base64UrlDecode(token));
            return payload.Length == 2 * GuidLength
                ? (new Guid(payload.AsSpan(0, GuidLength)), new Guid(payload.AsSpan(GuidLength)))
                : null;
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException)
        {
            return null;
        }
    }

    private async Task<IResult> RenderPreviewAsync(InvoicePrintDocument invoice, string? token, bool isShared, CancellationToken cancellationToken)
    {
        var setting = await settings.GetAsync(cancellationToken);
        var icon = new FileInfo(environment.GetAppIconPath(store.StoreSlug));
        var logoUrl = icon.Exists && !DemoAccess.IsDemo(User)
            ? $"/uploads/icons/app/{Uri.EscapeDataString(icon.Name)}?v={icon.LastWriteTimeUtc.Ticks}"
            : "/apple-touch-icon-180x180.png";

        string? shareUrl = null;
        string? qrImage = null;
        if (token is not null)
        {
            shareUrl = Url.RouteUrl(nameof(SharedPreviewAsync), new { token }, Request.Scheme)!;
            var qrSvg = QrCode.EncodeText(shareUrl, QrCode.Ecc.Low).ToSvgString(4);
            qrImage = $"data:image/svg+xml;base64,{Convert.ToBase64String(Encoding.UTF8.GetBytes(qrSvg))}";
        }

        Response.Headers["Referrer-Policy"] = "no-referrer";
        return new RazorComponentResult<InvoicePrintPreview>(new
        {
            Invoice = invoice,
            Setting = setting,
            LogoUrl = logoUrl,
            ShareUrl = shareUrl,
            QrImage = qrImage,
            IsShared = isShared,
        });
    }
}