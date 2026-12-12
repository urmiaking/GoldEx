using GoldEx.Shared.Enums;

namespace GoldEx.Shared.DTOs.Prices;

public record PriceSettingsScopeDto(Guid? StoreId, string Name, bool IsCurrent);
public record StorePriceSettingDto(PriceSettingDto Default, PriceProviderType? OverrideProviderType,
    string? OverrideSymbol, decimal? CurrentValue, string? Unit, DateTime? LastUpdate)
{
    public bool IsOverride => OverrideProviderType.HasValue;
    public PriceProviderType? EffectiveProviderType => OverrideProviderType ??
        (Default.IsProviderEnabled == true ? Default.ProviderType : null);
    public string? EffectiveSymbol => OverrideSymbol ?? Default.ProviderSymbol;
}
public record UpdateStorePriceProviderRequest(PriceProviderType? ProviderType, string? ProviderSymbol);

public record StorePriceProviderOptionDto(string Symbol, decimal Value, string Unit, DateTime LastUpdate);
