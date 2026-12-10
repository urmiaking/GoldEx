using GoldEx.Shared.Contracts.Hubs;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace GoldEx.Server.Hubs;

[Authorize]
public class SmartTrayHub : Hub<ISmartTrayHubClient>
{
    private readonly ILogger<SmartTrayHub> _logger;

    private readonly IStoreContext _store;

    public SmartTrayHub(ILogger<SmartTrayHub> logger, IStoreContext store)
    {
        _logger = logger;
        _store = store;
    }

    public static string StoreGroup(Guid id) => $"smart-tray:{id:N}";

    public override async Task OnConnectedAsync()
    {
        if (_store.StoreId is not { } id) { Context.Abort(); return; }
        await Groups.AddToGroupAsync(Context.ConnectionId, StoreGroup(id));
        _logger.LogDebug("SmartTrayHub client connected: {ConnectionId}", Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogDebug(exception, "SmartTrayHub client disconnected: {ConnectionId}", Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
