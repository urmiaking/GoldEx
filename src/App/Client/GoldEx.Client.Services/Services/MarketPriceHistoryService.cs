using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Sdk.Common.Exceptions;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;

namespace GoldEx.Client.Services.Services;

[ScopedService]
internal sealed class MarketPriceHistoryService(HttpClient client, JsonSerializerOptions jsonOptions) : IMarketPriceHistoryService
{
    public async Task<MarketPriceHistoryResponse?> GetHistoryAsync(Guid priceId, MarketPricePeriod period,
        CancellationToken cancellationToken = default)
    {
        using var response = await client.GetAsync(ApiUrls.Price.GetHistory(priceId, period), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        if (!response.IsSuccessStatusCode)
            throw HttpRequestFailedException.GetException(response.StatusCode, response);

        return await response.Content.ReadFromJsonAsync<MarketPriceHistoryResponse>(jsonOptions, cancellationToken)
            ?? throw new UnexpectedHttpResponseException();
    }
}
