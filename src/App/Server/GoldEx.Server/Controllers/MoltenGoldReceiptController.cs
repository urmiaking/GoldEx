using GoldEx.Sdk.Common;
using GoldEx.Server.Application.Reporting;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Application.Utilities;
using GoldEx.Server.Common.Authorization;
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
public sealed class MoltenGoldReceiptController(IMoltenGoldReceiptService receipts, IInvoicePrintService invoices,
    ISettingService settings, StoreContext store, IWebHostEnvironment environment,
    IDataProtectionProvider dataProtection) : ControllerBase
{
    private readonly IDataProtector shareProtector = dataProtection.CreateProtector("GoldEx.MoltenGoldReceipt.Share.v1");

    [HttpGet(ClientRoutes.Invoices.MoltenGoldReceipt)]
    [DemoRead]
    public async Task<IResult> PreviewAsync(Guid id, CancellationToken cancellationToken)
    {
        if (store.StoreId is not { } storeId || store.IsCustomDomain)
            return Results.Forbid();

        var receipt = await receipts.GetReceiptAsync(id, cancellationToken);
        if (receipt is null)
            return Results.NotFound();

        var token = DemoAccess.IsDemo(User) || (store.StoreSlug == "demo" || store.StoreSlug?.StartsWith("trial-", StringComparison.Ordinal) == true) ? null : CreateShareToken(storeId, id);
        return await RenderAsync(receipt, token, false, cancellationToken);
    }

    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Vitrine)]
    [HttpGet(ClientRoutes.Invoices.SharedMoltenGoldReceipt, Name = nameof(SharedMoltenGoldReceiptAsync))]
    public async Task<IResult> SharedMoltenGoldReceiptAsync(string token, CancellationToken cancellationToken)
    {
        if (DemoAccess.IsDemo(User) || ReadShareToken(token) is not { } share)
            return Results.NotFound();

        var slug = await invoices.GetActiveStoreSlugAsync(share.StoreId, cancellationToken);
        if (slug is null or "demo" || slug.StartsWith("trial-", StringComparison.Ordinal))
            return Results.NotFound();

        store.SetStore(share.StoreId, slug);
        // Same tenant-filtered receipt and current ledger snapshot as the authenticated preview.
        var receipt = await receipts.GetReceiptAsync(share.TradeId, cancellationToken);
        if (receipt is null)
            return Results.NotFound();
        return await RenderAsync(receipt, token, true, cancellationToken);
    }

    private string CreateShareToken(Guid storeId, Guid tradeId)
    {
        var payload = new byte[32];
        storeId.TryWriteBytes(payload.AsSpan(0, 16));
        tradeId.TryWriteBytes(payload.AsSpan(16));
        return WebEncoders.Base64UrlEncode(shareProtector.Protect(payload));
    }

    private (Guid StoreId, Guid TradeId)? ReadShareToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 256)
            return null;
        try
        {
            var payload = shareProtector.Unprotect(WebEncoders.Base64UrlDecode(token));
            return payload.Length == 32
                ? (new Guid(payload.AsSpan(0, 16)), new Guid(payload.AsSpan(16))) : null;
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException)
        {
            return null;
        }
    }

    private async Task<IResult> RenderAsync(MoltenGoldReceiptDocument receipt, string? token,
        bool isShared, CancellationToken cancellationToken)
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
            shareUrl = Url.RouteUrl(nameof(SharedMoltenGoldReceiptAsync), new { token }, Request.Scheme)!;
            var svg = QrCode.EncodeText(shareUrl, QrCode.Ecc.Low).ToSvgString(4);
            qrImage = $"data:image/svg+xml;base64,{Convert.ToBase64String(Encoding.UTF8.GetBytes(svg))}";
        }

        Response.Headers["Referrer-Policy"] = "no-referrer";
        return new RazorComponentResult<MoltenGoldReceiptPreview>(new
        {
            Receipt = receipt, Setting = setting, LogoUrl = logoUrl,
            ShareUrl = shareUrl, QrImage = qrImage, IsShared = isShared
        });
    }
}