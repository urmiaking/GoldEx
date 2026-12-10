using GoldEx.Server.Common.Authorization;
using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.Data;
using GoldEx.Sdk.Server.Api;
using GoldEx.Shared.DTOs.PaymentVouchers;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoldEx.Server.Controllers;

[Route(ApiRoutes.PaymentVouchers.Base)]
[Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}, Demo")]
public class PaymentVouchersController(IPaymentVoucherService service) : ApiControllerBase
{
    [HttpGet(ApiRoutes.PaymentVouchers.GetList)]
    [DemoRead]
    public async Task<IActionResult> GetListAsync(
        [FromQuery] RequestFilter filter,
        [FromQuery] PaymentVoucherFilter voucherFilter,
        [FromQuery] Guid? customerId,
        CancellationToken cancellationToken = default)
    {
        var list = await service.GetListAsync(filter, voucherFilter, customerId, cancellationToken);
        return Ok(list);
    }

    [HttpGet(ApiRoutes.PaymentVouchers.GetPendingList)]
    [DemoRead]
    public async Task<IActionResult> GetPendingListAsync(Guid customerId, CancellationToken cancellationToken = default)
    {
        var list = await service.GetPendingListAsync(customerId, cancellationToken);
        return Ok(list);
    }

    [HttpGet(ApiRoutes.PaymentVouchers.Get)]
    [DemoRead]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var voucher = await service.GetAsync(id, cancellationToken);
        return Ok(voucher);
    }

    [HttpGet(ApiRoutes.PaymentVouchers.GetByNumber)]
    [DemoRead]
    public async Task<IActionResult> GetAsync(long voucherNumber, CancellationToken cancellationToken = default)
    {
        var voucher = await service.GetAsync(voucherNumber, cancellationToken);
        return Ok(voucher);
    }

    [HttpPost(ApiRoutes.PaymentVouchers.Create)]
    [DemoWrite]
    [Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}, Demo")]
    public async Task<IActionResult> CreateAsync(PaymentVoucherRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await service.CreateAsync(request, cancellationToken);
        return Created();
    }

    [HttpPut(ApiRoutes.PaymentVouchers.Update)]
    [DemoWrite]
    [Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}, Demo")]
    public async Task<IActionResult> UpdateAsync(Guid id, PaymentVoucherRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await service.UpdateAsync(id, request, cancellationToken);
        return Ok();
    }

    [HttpDelete(ApiRoutes.PaymentVouchers.Delete)]
    [DemoWrite]
    [Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}, Demo")]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await service.DeleteAsync(id, cancellationToken);
        return Ok();
    }

    [HttpGet(ApiRoutes.PaymentVouchers.GetLastNumber)]
    [DemoRead]
    public async Task<IActionResult> GetLastNumberAsync(CancellationToken cancellationToken = default)
    {
        var lastNumber = await service.GetLastNumberAsync(cancellationToken);
        return Ok(lastNumber);
    }
}