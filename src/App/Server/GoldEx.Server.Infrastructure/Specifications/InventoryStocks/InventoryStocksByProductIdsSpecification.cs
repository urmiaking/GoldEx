using GoldEx.Sdk.Server.Infrastructure.Specifications;
using GoldEx.Server.Domain.InventoryStockAggregate;
using GoldEx.Server.Domain.ProductAggregate;

namespace GoldEx.Server.Infrastructure.Specifications.InventoryStocks;

public sealed class InventoryStocksByProductIdsSpecification : SpecificationBase<InventoryStock>
{
    public InventoryStocksByProductIdsSpecification(IReadOnlyCollection<ProductId> ids)
    {
        AddCriteria(x => x.ProductId.HasValue && ids.Contains(x.ProductId.Value));
    }
}
