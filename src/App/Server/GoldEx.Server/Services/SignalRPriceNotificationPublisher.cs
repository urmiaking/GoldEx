using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Hubs;
using GoldEx.Shared.Contracts.Hubs;
using GoldEx.Shared.DTOs.Prices;
using Microsoft.AspNetCore.SignalR;

namespace GoldEx.Server.Services;

[ScopedService]
public class SignalRPriceNotificationPublisher(
    IHubContext<PriceHub, IPriceHubClient> hubContext,
    ILogger<SignalRPriceNotificationPublisher> logger) : IPriceNotificationPublisher
{
    public async Task PublishPriceChangesAsync(List<PriceChangedNotificationDto> changes, CancellationToken cancellationToken = default)
    {
        if (changes.Count == 0) return;
        await PublishGlobalInvalidationAsync(cancellationToken);
    }

    public async Task PublishGlobalInvalidationAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // Never broadcast numeric rates: effective rates must be resolved by the authorized HTTP API.
            await hubContext.Clients.All.ReceivePriceInvalidation();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Failed to publish global price invalidation.");
        }
    }

    public async Task PublishStoreInvalidationsAsync(IReadOnlyCollection<Guid> storeIds, CancellationToken cancellationToken = default)
    {
        if (storeIds.Count == 0) return;
        try
        {
            await hubContext.Clients.Groups(storeIds.Select(PriceHub.StoreGroup).Distinct().ToList())
                .ReceivePriceInvalidation();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Failed to publish store price invalidation.");
        }
    }
}