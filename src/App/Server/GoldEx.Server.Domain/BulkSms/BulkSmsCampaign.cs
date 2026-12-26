using GoldEx.Server.Domain.Common;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Shared.DTOs.BulkSms;
namespace GoldEx.Server.Domain.BulkSms;
public sealed class BulkSmsCampaign : IStoreFiltered
{
    public Guid Id { get; set; }
    public StoreId StoreId { get; set; }
    public Guid CreatedBy { get; set; }
    public Guid RequestId { get; set; }
    public string Text { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public CampaignState State { get; set; }
    public List<BulkSmsRecipient> Recipients { get; set; } = [];
}
public sealed class BulkSmsRecipient : IStoreFiltered
{
    public StoreId StoreId { get; set; }
    public Guid CampaignId { get; set; }
    public Guid CustomerId { get; set; }
    public string Mobile { get; set; } = "";
    public string? RenderedText { get; set; }
    public SmsOutcome Outcome { get; set; }
    public int? ProviderId { get; set; }
    public Guid? PackId { get; set; }
}