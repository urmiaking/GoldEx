using GoldEx.Shared.DTOs.BulkSms;
namespace GoldEx.Shared.Services.Abstractions;
public interface IBulkSmsService
{
    Task<AudiencePage> AudienceAsync(AudienceFilter filter, int skip, int take, CancellationToken ct = default);
    Task<CampaignPreview> PrepareAsync(PrepareCampaign request, CancellationToken ct = default);
    Task<CampaignInfo> DispatchAsync(Guid id, bool retry, CancellationToken ct = default);
    Task<CampaignPage> HistoryAsync(CampaignFilter filter, int skip, int take, CancellationToken ct = default);
}