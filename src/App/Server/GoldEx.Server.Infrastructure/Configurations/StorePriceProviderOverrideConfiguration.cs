using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Server.Domain.PriceProviderMappingAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GoldEx.Server.Infrastructure.Configurations;

internal sealed class StorePriceProviderOverrideConfiguration : IEntityTypeConfiguration<StorePriceProviderOverride>
{
    public void Configure(EntityTypeBuilder<StorePriceProviderOverride> builder)
    {
        builder.ToTable("StorePriceProviderOverrides");
        builder.HasKey(x => new { x.StoreId, x.PriceId });
        builder.Property(x => x.PriceId).HasConversion(id => id.Value, value => new PriceId(value));
        builder.Property(x => x.ProviderSymbol).HasMaxLength(150).IsRequired();
        builder.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Price>().WithMany().HasForeignKey(x => x.PriceId).OnDelete(DeleteBehavior.Cascade);
    }
}
