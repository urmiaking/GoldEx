using GoldEx.Server.Common.Authorization;
using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.Definitions;
using GoldEx.Sdk.Server.Api;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoldEx.Server.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route(ApiRoutes.Price.Base)]
public class PriceController(IPriceService priceService) : ApiControllerBase
{
    [Authorize]
    [HttpGet(ApiRoutes.Price.GetHistory)]
    [DemoRead]
    public async Task<ActionResult<MarketPriceHistoryResponse>> GetHistoryAsync(Guid priceId, MarketPricePeriod period,
        [FromServices] IMarketPriceHistoryService historyService, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(period))
            return BadRequest();

        var result = await historyService.GetHistoryAsync(priceId, period, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [AllowAnonymous]
    [HttpGet(ApiRoutes.Price.Get)]
    [DemoRead]
    public async Task<IActionResult> GetAsync([FromQuery] bool? isPinned = null, CancellationToken cancellationToken = default)
    {
        var list = await priceService.GetListAsync(isPinned, cancellationToken);

        return Ok(list);
    }

    [AllowAnonymous]
    [HttpGet(ApiRoutes.Price.GetTitles)]
    [DemoRead]
    public async Task<IActionResult> GetTitlesAsync([FromQuery] MarketType[] marketTypes, CancellationToken cancellationToken = default)
    {
        var list = await priceService.GetTitlesAsync(marketTypes, cancellationToken);

        return Ok(list);
    }

    [AllowAnonymous]
    [HttpGet(ApiRoutes.Price.GetMarket)]
    [DemoRead]
    public async Task<IActionResult> GetAsync(MarketType marketType, CancellationToken cancellationToken = default)
    {
        var list = await priceService.GetListAsync(marketType, cancellationToken);

        return Ok(list);
    }

    [AllowAnonymous]
    [HttpGet(ApiRoutes.Price.GetUnit)]
    [DemoRead]
    public async Task<IActionResult> GetAsync(GoldUnitType unitType, Guid? priceUnitId, [FromQuery] bool applySafetyMargin, CancellationToken cancellationToken = default)
    {
        var price = await priceService.GetAsync(unitType, priceUnitId, applySafetyMargin, cancellationToken);
        return price is not null ? Ok(price) : NotFound();
    }

    [AllowAnonymous]
    [HttpGet(ApiRoutes.Price.GetExchange)]
    [DemoRead]
    public async Task<IActionResult> GetExchangeRateAsync(Guid primaryPriceUnitId, Guid secondaryPriceUnitId, CancellationToken cancellationToken = default)
    {
        var exchangeRate = await priceService.GetExchangeRateAsync(primaryPriceUnitId, secondaryPriceUnitId, cancellationToken);
        return Ok(exchangeRate);
    }

    [AllowAnonymous]
    [HttpGet(ApiRoutes.Price.GetByPriceUnit)]
    [DemoRead]
    public async Task<IActionResult> GetByPriceUnitAsync(Guid priceUnitId, CancellationToken cancellationToken = default)
    {
        var price = await priceService.GetAsync(priceUnitId, cancellationToken);
        return price is not null ? Ok(price) : NotFound();
    }

    [AllowAnonymous]
    [HttpGet(ApiRoutes.Price.GetByCatalog)]
    [DemoRead]
    public async Task<IActionResult> GetByCatalogAsync(PriceCatalog priceCatalog, CancellationToken cancellationToken = default)
    {
        var price = await priceService.GetAsync(priceCatalog, cancellationToken);
        return price is not null ? Ok(price) : NotFound();
    }

    [Authorize(Roles = BuiltinRoles.Administrators, Policy = GoldEx.Shared.Constants.PaidStoreManagementPolicy.Name)]
    [HttpGet(ApiRoutes.Price.GetSettings)]
    public async Task<IActionResult> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var settings = await priceService.GetSettingsAsync(cancellationToken);
        return Ok(settings);
    }

    [HttpGet(ApiRoutes.Price.ProviderCatalog)]
    [Authorize(Policy = GoldEx.Shared.Constants.PaidStoreManagementPolicy.Name)]
    public async Task<ActionResult<GetPriceProviderCatalogResponse>> GetProviderCatalogAsync(
        [FromQuery] PriceProviderType providerType,
        [FromQuery] MarketType? marketType,
        CancellationToken cancellationToken = default)
    {
        var result = await priceService.GetProviderCatalogAsync(providerType, marketType, cancellationToken);
        return Ok(result);
    }

    [HttpGet(ApiRoutes.Price.ProviderValidate)]
    [Authorize(Policy = GoldEx.Shared.Constants.PaidStoreManagementPolicy.Name)]
    public async Task<ActionResult<ValidatePriceProviderResponse>> ValidateProviderSymbolAsync(
        Guid priceId,
        PriceProviderType providerType,
        string providerSymbol,
        CancellationToken cancellationToken = default)
    {
        var result = await priceService.ValidateProviderSymbolAsync(priceId, providerType, providerSymbol, cancellationToken);
        return Ok(result);
    }

    [HttpPut(ApiRoutes.Price.UpdateStatus)]
    [Authorize(Roles = BuiltinRoles.Administrators, Policy = GoldEx.Shared.Constants.PaidStoreManagementPolicy.Name)]
    public async Task<IActionResult> UpdateStatusAsync(Guid id, UpdatePriceStatusRequest request, CancellationToken cancellationToken = default)
    {
        await priceService.SetStatusAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPut(ApiRoutes.Price.SetPinned)]
    [Authorize(Roles = BuiltinRoles.Administrators, Policy = GoldEx.Shared.Constants.PaidStoreManagementPolicy.Name)]
    public async Task<IActionResult> SetPinnedAsync(Guid id, bool isPinned, CancellationToken cancellationToken = default)
    {
        await priceService.SetPinnedAsync(id, isPinned, cancellationToken);
        return NoContent();
    }

    [RequestSizeLimit(2_000_000)]
    [HttpPut(ApiRoutes.Price.UpdateSetting)]
    [Authorize(Roles = BuiltinRoles.Administrators, Policy = GoldEx.Shared.Constants.PaidStoreManagementPolicy.Name)]
    public async Task<IActionResult> UpdateSettingAsync(Guid id, UpdatePriceSettingRequest request, CancellationToken cancellationToken = default)
    {
        await priceService.UpdateAsync(id, request, cancellationToken);
        return NoContent();
    }
}
