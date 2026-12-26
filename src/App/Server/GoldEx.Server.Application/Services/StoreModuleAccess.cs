using GoldEx.Sdk.Server.Application.Exceptions;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Server.Application.Services;

public enum StoreModule { SmartTray, Ai, Vitrine, BulkSms }

public static class StoreModuleAccess
{
    public static async Task<bool> IsEnabledAsync(GoldExDbContext db, StoreId? storeId, StoreModule module, CancellationToken ct = default)
    {
        if (storeId is not { } id) return false;
        var store = await db.Set<Store>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
        if (store is null || store.IsDemoStore) return false;
        return module switch
        {
            StoreModule.SmartTray => store.SmartTrayEnabled,
            StoreModule.Ai => store.AiEnabled,
            StoreModule.BulkSms => store.BulkSmsEnabled,
            StoreModule.Vitrine => store.VitrineEnabled,
            _ => false
        };
    }

    public static async Task RequireAsync(GoldExDbContext db, StoreId? storeId, StoreModule module, CancellationToken ct = default)
    {
        if (!await IsEnabledAsync(db, storeId, module, ct))
            throw new ForbiddenException("این قابلیت برای فروشگاه فعال نیست.");
    }
}