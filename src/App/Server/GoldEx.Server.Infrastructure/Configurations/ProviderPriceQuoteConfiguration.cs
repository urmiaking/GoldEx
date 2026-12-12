using GoldEx.Server.Domain.PriceProviderMappingAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GoldEx.Server.Infrastructure.Configurations;

internal sealed class ProviderPriceQuoteConfiguration : IEntityTypeConfiguration<ProviderPriceQuote>
{
    public void Configure(EntityTypeBuilder<ProviderPriceQuote> builder)
    {
        builder.ToTable("ProviderPriceQuotes");
        builder.HasKey(x => new { x.ProviderType, x.NormalizedSymbol });
        builder.Property(x => x.NormalizedSymbol).HasMaxLength(150).UseCollation("Latin1_General_100_BIN2").IsRequired();
        builder.Property(x => x.CurrentValue).HasPrecision(36, 10);
        builder.Property(x => x.Unit).HasMaxLength(50).IsRequired();
        builder.Property(x => x.DailyChangeRate).HasMaxLength(50).IsRequired();
    }
}
