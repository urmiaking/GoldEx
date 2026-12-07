using GoldEx.Sdk.Common;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Application.Utilities;
using GoldEx.Server.Common.Authorization;
using GoldEx.Server.Components.Invoices;
using GoldEx.Shared.Constants;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace GoldEx.Server.Controllers;

[Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}, Demo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MoltenGoldReceiptController(IMoltenGoldReceiptService receipts, ISettingService settings,
    StoreContext store, IWebHostEnvironment environment) : ControllerBase
{
    [HttpGet(ClientRoutes.Invoices.MoltenGoldReceipt)]
    [DemoRead]
    public async Task<IResult> PreviewAsync(Guid id, CancellationToken cancellationToken)
    {
        if (store.StoreId is null || store.IsCustomDomain)
            return Results.Forbid();

        var receipt = await receipts.GetReceiptAsync(id, cancellationToken);
        if (receipt is null)
            return Results.NotFound();

        var setting = await settings.GetAsync(cancellationToken);
        var icon = new FileInfo(environment.GetAppIconPath(store.StoreSlug));
        var logoUrl = icon.Exists && !DemoAccess.IsDemo(User)
            ? $"/uploads/icons/app/{Uri.EscapeDataString(icon.Name)}?v={icon.LastWriteTimeUtc.Ticks}"
            : "/apple-touch-icon-180x180.png";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        return new RazorComponentResult<MoltenGoldReceiptPreview>(new { Receipt = receipt, Setting = setting, LogoUrl = logoUrl });
    }
}
