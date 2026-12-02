using System.Net.Http.Json;
using System.Text.Json;
using GoldEx.Sdk.Common.DependencyInjections;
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
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<DemoAccountResponse>>(jsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("Demo account list is unavailable.");
    }
}
