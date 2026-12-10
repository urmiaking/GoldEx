using System.Net.Http.Json;
using System.Text.Json;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Sdk.Common.Exceptions;
using GoldEx.Shared.DTOs.UserAccounts;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;

namespace GoldEx.Client.Services.Services;

[ScopedService]
internal sealed class DemoAccountAdminService(HttpClient client, JsonSerializerOptions jsonOptions) : IDemoAccountAdminService
{
    public async Task<List<DemoAccountResponse>> GetListAsync(CancellationToken cancellationToken = default)
    {
        using var response = await client.GetAsync(ApiUrls.UserAccounts.GetDemoAccounts(), cancellationToken);
        if (!response.IsSuccessStatusCode) throw HttpRequestFailedException.GetException(response.StatusCode, response);
        return await response.Content.ReadFromJsonAsync<List<DemoAccountResponse>>(jsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("Demo account list is unavailable.");
    }
    public async Task ManageAsync(Guid id, DemoAdminRequest request, CancellationToken cancellationToken = default)
    {
        using var response = await client.PostAsJsonAsync(ApiUrls.UserAccounts.ManageDemoAccount(id), request, jsonOptions, cancellationToken);
        if (!response.IsSuccessStatusCode) throw HttpRequestFailedException.GetException(response.StatusCode, response);
    }
}
