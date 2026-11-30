using GoldEx.Server.Domain.VitrineCollectionAggregate;
using GoldEx.Server.Domain.ProductAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GoldEx.Server.Infrastructure.Configurations;

internal class VitrineCollectionConfiguration : IEntityTypeConfiguration<VitrineCollection>
{
    public void Configure(EntityTypeBuilder<VitrineCollection> builder)
    {
        builder.ToTable("VitrineCollections");
        builder.Property(x => x.Title).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Slug).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.CoverImageUrl).HasMaxLength(500);
        builder.HasIndex(x => new { x.StoreId, x.Slug }).IsUnique();
        builder.HasIndex(x => new { x.StoreId, x.DisplayOrder });
    }
}

internal class ProductVitrineCollectionConfiguration : IEntityTypeConfiguration<ProductVitrineCollection>
{
    public void Configure(EntityTypeBuilder<ProductVitrineCollection> builder)
    {
        builder.ToTable("ProductVitrineCollections");
        builder.HasKey(x => new { x.ProductId, x.CollectionId });
        builder.Property(x => x.ProductId).HasConversion(x => x.Value, x => new ProductId(x));
        builder.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<VitrineCollection>().WithMany().HasForeignKey(x => x.CollectionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.StoreId, x.CollectionId });
    }
}
