using GoldEx.Server.Application.Services;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Routings;
using Microsoft.AspNetCore.Http;

namespace GoldEx.Server.Common.Middlewares;

public class StoreModuleMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, StoreContext store, GoldExDbContext db)
    {
        var path = context.Request.Path;
        StoreModule? module = null;
        if (path.StartsWithSegments(ApiRoutes.SmartTrays.Base) || path.StartsWithSegments(ApiRoutes.Hubs.SmartTrays))
            module = StoreModule.SmartTray;
        else if (path.StartsWithSegments("/api/bulk-sms"))
            module = StoreModule.BulkSms;
        else if (path.StartsWithSegments(ApiRoutes.Mcp.Base) || path.StartsWithSegments("/api/mcp") ||
                 path.StartsWithSegments(ApiRoutes.PersonalAccessTokens.Base) || path.StartsWithSegments("/oauth/authorize"))
            module = StoreModule.Ai;
        else if (path.StartsWithSegments(ApiRoutes.Vitrine.Base) &&
                 (path.StartsWithSegments("/api/vitrine/manage") || !HttpMethods.IsGet(context.Request.Method)))
            module = StoreModule.Vitrine;

        if (module.HasValue && context.User.Identity?.IsAuthenticated == true &&
            !await StoreModuleAccess.IsEnabledAsync(db, store.StoreId is { } id ? new StoreId(id) : null, module.Value, context.RequestAborted))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsync("Module is disabled for this store.", context.RequestAborted);
            return;
        }
        await next(context);
    }
}