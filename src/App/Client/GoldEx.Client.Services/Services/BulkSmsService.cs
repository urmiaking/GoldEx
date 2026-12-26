using System.Net.Http.Json;
using System.Text.Json;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Sdk.Common.Exceptions;
using GoldEx.Shared.DTOs.BulkSms;
using GoldEx.Shared.Services.Abstractions;
namespace GoldEx.Client.Services.Services;
[ScopedService]
internal sealed class BulkSmsService(HttpClient http,JsonSerializerOptions json) : IBulkSmsService
{
    private const string Base="/api/bulk-sms";
    private async Task<T> Read<T>(Task<HttpResponseMessage> request,CancellationToken ct)
    {
        using var res=await request;
        if (!res.IsSuccessStatusCode) throw HttpRequestFailedException.GetException(res.StatusCode,res);
        return await res.Content.ReadFromJsonAsync<T>(json,ct) ?? throw new UnexpectedHttpResponseException();
    }
    public Task<AudiencePage> AudienceAsync(AudienceFilter filter,int skip,int take,CancellationToken ct=default)
        =>Read<AudiencePage>(http.GetAsync($"{Base}/audience?q={Uri.EscapeDataString(filter.Query??"")}&type={filter.Type}&skip={skip}&take={take}",ct),ct);
    public Task<CampaignPreview> PrepareAsync(PrepareCampaign request,CancellationToken ct=default)=>Read<CampaignPreview>(http.PostAsJsonAsync($"{Base}/preview",request,json,ct),ct);
    public Task<CampaignInfo> DispatchAsync(Guid id,bool retry,CancellationToken ct=default)=>Read<CampaignInfo>(http.PostAsync($"{Base}/{id}/confirm?retry={retry.ToString().ToLowerInvariant()}",null,ct),ct);
    public Task<CampaignPage> HistoryAsync(CampaignFilter filter,int skip,int take,CancellationToken ct=default)=>Read<CampaignPage>(http.GetAsync($"{Base}/history?q={Uri.EscapeDataString(filter.Query??"")}&status={filter.Status}&skip={skip}&take={take}",ct),ct);
}