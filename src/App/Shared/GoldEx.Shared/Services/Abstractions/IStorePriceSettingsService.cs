using GoldEx.Shared.DTOs.Prices;

namespace GoldEx.Shared.Services.Abstractions;

public interface IStorePriceSettingsService
{
    Task<List<PriceSettingsScopeDto>> GetScopesAsync(CancellationToken ct = default);
    Task<List<StorePriceSettingDto>> GetAsync(Guid storeId, CancellationToken ct = default);
    Task<List<StorePriceProviderOptionDto>> GetOptionsAsync(Guid storeId, Guid priceId, GoldEx.Shared.Enums.PriceProviderType providerType, CancellationToken ct = default);
    Task UpdateAsync(Guid storeId, Guid priceId, UpdateStorePriceProviderRequest request, CancellationToken ct = default);
}
