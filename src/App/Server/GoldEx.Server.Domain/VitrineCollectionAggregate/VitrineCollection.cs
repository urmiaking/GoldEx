using GoldEx.Sdk.Server.Domain.Entities;
using GoldEx.Server.Domain.Common;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Domain.ProductAggregate;

namespace GoldEx.Server.Domain.VitrineCollectionAggregate;

public class VitrineCollection : EntityBase<Guid>, IStoreFiltered
{
    private VitrineCollection() { }
    public StoreId StoreId { get; private set; }
    public string Title { get; private set; } = "";
    public string Slug { get; private set; } = "";
    public string? Description { get; private set; }
    public string? CoverImageUrl { get; private set; }
    public bool IsActive { get; private set; }
    public int DisplayOrder { get; private set; }

    public static VitrineCollection Create(StoreId storeId, int order)
        => new() { Id = Guid.CreateVersion7(), StoreId = storeId, DisplayOrder = order };

    public void Update(string title, string slug, string? description, string? cover, bool active)
    {
        Title = title;
        Slug = slug;
        Description = description;
        CoverImageUrl = cover;
        IsActive = active;
    }

    public void MoveTo(int order) => DisplayOrder = order;
}

public class ProductVitrineCollection : EntityBase, IStoreFiltered
{
    private ProductVitrineCollection() { }
    public StoreId StoreId { get; private set; }
    public ProductId ProductId { get; private set; }
    public Guid CollectionId { get; private set; }

    public static ProductVitrineCollection Create(StoreId storeId, ProductId productId, Guid collectionId)
        => new() { StoreId = storeId, ProductId = productId, CollectionId = collectionId };
}
