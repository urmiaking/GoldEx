using GoldEx.Sdk.Common;
using GoldEx.Sdk.Server.Api;
using GoldEx.Shared.DTOs.BulkSms;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace GoldEx.Server.Controllers;
[Route("api/bulk-sms")]
[Authorize(Roles=$"{BuiltinRoles.Administrators},{BuiltinRoles.Owners}")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class BulkSmsController(IBulkSmsService service) : ApiControllerBase
{
    [HttpGet("audience")]
    public Task<AudiencePage> Audience(string? q,CustomerType? type,int skip,int take,CancellationToken ct)
        =>service.AudienceAsync(new(q,type),skip,take,ct);
    [HttpPost("preview")]
    public Task<CampaignPreview> Preview([FromBody] PrepareCampaign request,CancellationToken ct)=>service.PrepareAsync(request,ct);
    [HttpPost("{id:guid}/confirm")]
    public Task<CampaignInfo> Confirm(Guid id,bool retry,CancellationToken ct)=>service.DispatchAsync(id,retry,ct);
    [HttpGet("history")]
    public Task<CampaignPage> History(string? q, CampaignStatusFilter status, int skip, int take, CancellationToken ct)=>service.HistoryAsync(new(q,status),skip,take,ct);
}