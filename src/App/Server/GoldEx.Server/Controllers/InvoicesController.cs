using GoldEx.Server.Common.Authorization;
using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.Data;
using GoldEx.Sdk.Server.Api;
using GoldEx.Shared.DTOs.Invoices;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GoldEx.Server.Controllers;

[Route(ApiRoutes.Invoices.Base)]
[Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}, Demo")]
public class InvoicesController(IInvoiceService service) : ApiControllerBase
{
    [HttpPost(ApiRoutes.Invoices.Create)]
    [DemoWrite]
    [Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}, Demo")]
    public async Task<IActionResult> CreateAsync(InvoiceRequestDto request, CancellationToken cancellationToken = default)
    {
        var id = await service.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, id);
    }

    [HttpPut(ApiRoutes.Invoices.Update)]
    [DemoWrite]
    [Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}, Demo")]
    public async Task<IActionResult> UpdateAsync(Guid id, InvoiceRequestDto request, CancellationToken cancellationToken = default)
    {
        await service.UpdateAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpDelete(ApiRoutes.Invoices.Delete)]
    [DemoWrite]
    [Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}, Demo")]
    public async Task<IActionResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet(ApiRoutes.Invoices.GetList)]
    [DemoRead]
    public async Task<IActionResult> GetListAsync([FromQuery] RequestFilter filter, [FromQuery] InvoiceFilter invoiceFilter,
        [FromQuery] Guid? customerId, CancellationToken cancellationToken = default)
    {
        var list = await service.GetListAsync(filter, invoiceFilter, customerId, cancellationToken);
        return Ok(list);
    }

    [HttpGet(ApiRoutes.Invoices.GetCustomerInvoices)]
    [DemoRead]
    public async Task<IActionResult> GetCustomerInvoicesAsync(Guid customerId, [FromQuery] RequestFilter filter,
        CancellationToken cancellationToken = default)
    {
        var list = await service.GetCustomerInvoicesAsync(customerId, filter, cancellationToken);
        return Ok(list);
    }

    [HttpGet(ApiRoutes.Invoices.Get)]
    [DemoRead]
    public async Task<IActionResult> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await service.GetAsync(id, cancellationToken);
        return Ok(item);
    }

    [HttpGet(ApiRoutes.Invoices.GetByNumber)]
    [DemoRead]
    public async Task<IActionResult> GetAsync(long invoiceNumber, InvoiceType invoiceType, CancellationToken cancellationToken = default)
    {
        var item = await service.GetAsync(invoiceNumber, invoiceType, cancellationToken);
        return Ok(item);
    }

    [HttpGet(ApiRoutes.Invoices.GetLastNumber)]
    [DemoRead]
    public async Task<IActionResult> GetLastNumberAsync(InvoiceType invoiceType, CancellationToken cancellationToken = default)
    {
        var lastNumber = await service.GetLastNumberAsync(invoiceType, cancellationToken);
        return Ok(lastNumber);
    }

    [HttpPost(ApiRoutes.Invoices.SendReminder)]
    [Authorize(Roles = $"{BuiltinRoles.Administrators}, {BuiltinRoles.Owners}")]
    public async Task<IActionResult> SendReminderAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await service.SendReminderAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet(ApiRoutes.Invoices.GetOverviewStats)]
    [DemoRead]
    public async Task<IActionResult> GetOverviewStatsAsync(CancellationToken cancellationToken = default)
    {
        var stats = await service.GetOverviewStatsAsync(cancellationToken);
        return Ok(stats);
    }
}
