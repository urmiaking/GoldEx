using GoldEx.Server.Domain.Common;
using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Shared.Enums;

namespace GoldEx.Server.Domain.PriceProviderMappingAggregate;

/// <summary>A store-specific choice. Absence of a row means inherit the global mapping.</summary>
public sealed class StorePriceProviderOverride : IStoreFiltered
{
    private StorePriceProviderOverride() { }

    public StoreId StoreId { get; private set; }
    public PriceId PriceId { get; private set; }
    public PriceProviderType ProviderType { get; private set; }
    public string ProviderSymbol { get; private set; } = string.Empty;

    public static StorePriceProviderOverride Create(StoreId storeId, PriceId priceId,
        PriceProviderType providerType, string providerSymbol)
    {
        var item = new StorePriceProviderOverride { StoreId = storeId, PriceId = priceId };
        item.SetProvider(providerType, providerSymbol);
        return item;
    }

    public void SetProvider(PriceProviderType providerType, string providerSymbol)
    {
        ProviderPriceQuote.ValidateProvider(providerType);
        ProviderPriceQuote.NormalizeSymbol(providerSymbol);
        ProviderType = providerType;
        ProviderSymbol = providerSymbol.Trim();
    }
}
