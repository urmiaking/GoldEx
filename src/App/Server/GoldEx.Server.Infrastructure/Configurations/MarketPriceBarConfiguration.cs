using GoldEx.Server.Domain.PriceAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GoldEx.Server.Infrastructure.Configurations;

internal sealed class MarketPriceBarConfiguration : IEntityTypeConfiguration<MarketPriceBar>
{
    public void Configure(EntityTypeBuilder<MarketPriceBar> builder)
    {
        builder.ToTable("MarketPriceBars");
        builder.HasKey(x => new { x.Catalog, x.Intraday, x.At });
        builder.Property(x => x.Open).HasPrecision(28, 8);
        builder.Property(x => x.High).HasPrecision(28, 8);
        builder.Property(x => x.Low).HasPrecision(28, 8);
        builder.Property(x => x.Close).HasPrecision(28, 8);
    }
}
