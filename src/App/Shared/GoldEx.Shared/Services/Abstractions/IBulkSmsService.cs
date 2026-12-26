using GoldEx.Shared.DTOs.BulkSms;
namespace GoldEx.Shared.Services.Abstractions;
public interface IBulkSmsService
{
    Task<AudiencePage> AudienceAsync(AudienceFilter filter, int skip, int take, CancellationToken ct = default);
    Task<CampaignInfo> PrepareAsync(PrepareCampaign request, CancellationToken ct = default);
    Task<CampaignInfo> DispatchAsync(Guid id, bool retry, CancellationToken ct = default);
    Task<List<CampaignInfo>> HistoryAsync(CancellationToken ct = default);
}