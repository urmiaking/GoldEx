using GoldEx.Sdk.Common;
using GoldEx.Sdk.Server.Api;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoldEx.Server.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("/api/store-price-settings")]
[Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}")]
public sealed class StorePriceSettingsController(IStorePriceSettingsService service) : ApiControllerBase
{
    [HttpGet("scopes")]
    public async Task<IActionResult> GetScopesAsync(CancellationToken ct) => Ok(await service.GetScopesAsync(ct));

    [HttpGet("{storeId:guid}")]
    public async Task<IActionResult> GetAsync(Guid storeId, CancellationToken ct) => Ok(await service.GetAsync(storeId, ct));

    [HttpGet("{storeId:guid}/{priceId:guid}/options/{providerType}")]
    public async Task<IActionResult> GetOptionsAsync(Guid storeId, Guid priceId,
        GoldEx.Shared.Enums.PriceProviderType providerType, CancellationToken ct) =>
        Ok(await service.GetOptionsAsync(storeId, priceId, providerType, ct));

    [HttpPut("{storeId:guid}/{priceId:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid storeId, Guid priceId,
        UpdateStorePriceProviderRequest request, CancellationToken ct)
    {
        await service.UpdateAsync(storeId, priceId, request, ct);
        return NoContent();
    }
}
