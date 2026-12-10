using System.Data;
using System.Security.Claims;
using GoldEx.Sdk.Server.Domain.Entities.Identity;
using GoldEx.Server.Domain.Common;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Constants;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.Configuration;

namespace GoldEx.Server.Application.Services;

/// <summary>All destructive operations are restricted to a registration-owned trial workspace.</summary>
public sealed class DemoTrialLifecycleService(GoldExDbContext db, UserManager<AppUser> users, IConfiguration configuration)
{
    public async Task<bool> DeleteAsync(Guid registrationId, bool purgeStore, bool eraseHistory, bool automatic, CancellationToken ct)
    {
        await using var gate = await DemoTrialLock.AcquireAsync(db, registrationId, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var record = await db.Set<DemoRegistrationRecord>().FindAsync([registrationId], ct);
        var user = await users.FindByIdAsync(registrationId.ToString());
        if (record is null && user is null) return false;
        if (record?.ConvertedAt is not null) return false;
        if (!Guid.TryParse(configuration["Demo:StoreId"], out var templateId) || templateId == Guid.Empty) return false;
        var storeId = record?.StoreId ?? Guid.Empty;
        var now = DateTimeOffset.UtcNow;
        if (user is not null)
        {
            var roles = await users.GetRolesAsync(user);
            var claims = await users.GetClaimsAsync(user);
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims));
            if (user.UserName?.StartsWith("demo_", StringComparison.Ordinal) != true ||
                roles.Count != 1 || roles[0] != DemoAccess.Role ||
                claims.Count(x => x.Type == DemoAccess.StoreClaim) != 1 ||
                claims.Count(x => x.Type == DemoAccess.ExpiryClaim) != 1 ||
                !Guid.TryParse(principal.FindFirst(DemoAccess.StoreClaim)?.Value, out var claimed) ||
                claimed == Guid.Empty || (storeId != Guid.Empty && claimed != storeId))
                return false;
            storeId = claimed;
            var expiry = DemoAccess.GetExpiry(principal);
            if (expiry is null || automatic && expiry.Value.AddDays(storeId == templateId ? 0 : 23) > now)
                return false;
            if (record is null)
            {
                record = new DemoRegistrationRecord(user.Id, storeId, user.UserName!,
                    DemoAccessService.NormalizeMobile(principal.FindFirst(DemoAccess.PhoneClaim)?.Value), expiry);
                db.Add(record);
            }
        }
        else if (automatic && (record?.ExpiresAt is not { } expires || expires.AddDays(23) > now)) return false;

        var store = await db.Set<Store>().SingleOrDefaultAsync(s => s.Id == new StoreId(storeId), ct);
        var legacy = storeId == templateId && (store is null || store.Slug == "demo");
        var owned = store is not null && DemoTrialStoreService.OwnsStore(store, registrationId);
        if (!legacy && !owned && store is not null) return false;
        if (user is not null)
        {
            var memberships = await db.Set<StoreUser>().Where(m => m.UserId == user.Id).ToListAsync(ct);
            if (memberships.Count != 1 || memberships[0].StoreId.Value != storeId) return false;
            db.RemoveRange(memberships);
            var result = await users.DeleteAsync(user);
            if (!result.Succeeded) throw new InvalidOperationException("Identity account deletion failed.");
        }
        if (automatic && user is null && store is null) return false;
        if (purgeStore && owned)
        {
            // Any unrelated membership or registration means this is no longer a disposable workspace.
            if (await db.Set<StoreUser>().AnyAsync(m => m.StoreId == store!.Id && m.UserId != registrationId, ct) ||
                await db.Set<DemoRegistrationRecord>().AnyAsync(r => r.StoreId == storeId && r.Id != registrationId, ct))
                throw new InvalidOperationException("فروشگاه دارای مالکیت دیگری است و قابل حذف خودکار نیست.");
            await PurgeTenantAsync(store!, ct);
        }
        if (eraseHistory && record is not null && (legacy || purgeStore || store is null))
            db.Remove(record);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private async Task PurgeTenantAsync(Store store, CancellationToken ct)
    {
        // Track all tenant roots first, including owned children. EF orders FK-dependent deletes;
        // an unexpected restrictive FK rolls back the complete transaction instead of partially deleting.
        var storeId = store.Id;
        var method = typeof(DemoTrialLifecycleService).GetMethod(nameof(LoadTenantAsync),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        foreach (var type in db.Model.GetEntityTypes().Where(t => !t.IsOwned() && t.BaseType == null &&
            typeof(IStoreFiltered).IsAssignableFrom(t.ClrType)))
        {
            await (Task)method.MakeGenericMethod(type.ClrType).Invoke(this, [storeId, ct])!;
        }
        var roots = db.ChangeTracker.Entries().Where(e => e.Entity is IStoreFiltered entity && entity.StoreId == storeId)
            .Select(e => e.Entity).ToArray();
        db.ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
        db.ChangeTracker.DeleteOrphansTiming = CascadeTiming.OnSaveChanges;
        db.RemoveRange(roots);
        db.Remove(store);
    }

    private async Task LoadTenantAsync<TEntity>(StoreId id, CancellationToken ct) where TEntity : class, IStoreFiltered
        => await db.Set<TEntity>().IgnoreQueryFilters().Where(e => e.StoreId == id).LoadAsync(ct);
}