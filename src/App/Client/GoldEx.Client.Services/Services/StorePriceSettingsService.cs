using System.Net.Http.Json;
using System.Text.Json;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Sdk.Common.Exceptions;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Services.Abstractions;

namespace GoldEx.Client.Services.Services;

[ScopedService]
internal sealed class StorePriceSettingsService(HttpClient client, JsonSerializerOptions jsonOptions) : IStorePriceSettingsService
{
    public Task<List<PriceSettingsScopeDto>> GetScopesAsync(CancellationToken ct = default) =>
        GetAsync<List<PriceSettingsScopeDto>>("/api/store-price-settings/scopes", ct);

    public Task<List<StorePriceSettingDto>> GetAsync(Guid storeId, CancellationToken ct = default) =>
        GetAsync<List<StorePriceSettingDto>>($"/api/store-price-settings/{storeId}", ct);

    private async Task<T> GetAsync<T>(string url, CancellationToken ct)
    {
        using var response = await client.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode) throw HttpRequestFailedException.GetException(response.StatusCode, response);
        return (await response.Content.ReadFromJsonAsync<T>(jsonOptions, ct)) ?? throw new UnexpectedHttpResponseException();
    }

    public Task<List<StorePriceProviderOptionDto>> GetOptionsAsync(Guid storeId, Guid priceId,
        GoldEx.Shared.Enums.PriceProviderType providerType, CancellationToken ct = default) =>
        GetAsync<List<StorePriceProviderOptionDto>>($"/api/store-price-settings/{storeId}/{priceId}/options/{providerType}", ct);

    public async Task UpdateAsync(Guid storeId, Guid priceId, UpdateStorePriceProviderRequest request, CancellationToken ct = default)
    {
        using var response = await client.PutAsJsonAsync($"/api/store-price-settings/{storeId}/{priceId}", request, jsonOptions, ct);
        if (!response.IsSuccessStatusCode) throw HttpRequestFailedException.GetException(response.StatusCode, response);
    }
}
