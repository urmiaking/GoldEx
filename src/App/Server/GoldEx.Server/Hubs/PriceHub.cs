using GoldEx.Shared.Constants;
using GoldEx.Shared.Contracts.Hubs;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.SignalR;

namespace GoldEx.Server.Hubs;

public class PriceHub(IStoreContext store) : Hub<IPriceHubClient>
{
    public static string StoreGroup(Guid id) => $"prices:store:{id:N}";

    public override async Task OnConnectedAsync()
    {
        // Membership is derived from StoreResolutionMiddleware, not a client-supplied store ID.
        if (Context.User?.Identity?.IsAuthenticated == true && !DemoAccess.IsDemo(Context.User))
        {
            if (store.StoreId is not { } id)
            {
                Context.Abort();
                return;
            }
            await Groups.AddToGroupAsync(Context.ConnectionId, StoreGroup(id));
        }
        await base.OnConnectedAsync();
    }
}