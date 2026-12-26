using GoldEx.Server.Domain.BulkSms;
using GoldEx.Shared.DTOs.BulkSms;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace GoldEx.Server.Infrastructure.Configurations;
internal sealed class BulkSmsCampaignConfiguration : IEntityTypeConfiguration<BulkSmsCampaign>
{
    public void Configure(EntityTypeBuilder<BulkSmsCampaign> b)
    {
        b.ToTable("BulkSmsCampaigns"); b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.StoreId, x.Id }); b.Property(x => x.Text).HasMaxLength(BulkSmsRules.MaxLength);
        b.HasIndex(x => new { x.StoreId, x.CreatedBy, x.RequestId }).IsUnique(); b.HasIndex(x => new { x.StoreId, x.CreatedUtc });
        b.HasMany(x => x.Recipients).WithOne().HasForeignKey(x => new { x.StoreId, x.CampaignId }).HasPrincipalKey(x => new { x.StoreId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}
internal sealed class BulkSmsRecipientConfiguration : IEntityTypeConfiguration<BulkSmsRecipient>
{
    public void Configure(EntityTypeBuilder<BulkSmsRecipient> b)
    {
        b.ToTable("BulkSmsRecipients"); b.HasKey(x => new { x.CampaignId, x.Mobile });
        b.Property(x => x.RenderedText).HasMaxLength(BulkSmsRules.MaxLength);
        b.Property(x => x.Mobile).IsUnicode(false).HasMaxLength(11); b.HasIndex(x => new { x.StoreId, x.CampaignId, x.Outcome });
    }
}