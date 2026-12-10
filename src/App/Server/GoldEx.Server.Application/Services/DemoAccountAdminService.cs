using System.Security.Claims;
using System.Data;
using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Sdk.Server.Application.Abstractions;
using GoldEx.Sdk.Server.Domain.Entities.Identity;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.ProductAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Constants;
using GoldEx.Shared.DTOs.UserAccounts;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GoldEx.Server.Application.Services;

[ScopedService]
internal sealed class DemoAccountAdminService(
    GoldExDbContext db, UserManager<AppUser> users, IUserContext userContext, IConfiguration configuration)
    : IDemoAccountAdminService
{
    private void EnsureAdmin()
    {
        if (!userContext.IsInRole(BuiltinRoles.Administrators)) throw new UnauthorizedAccessException();
    }

    public async Task<List<DemoAccountResponse>> GetListAsync(CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var ct = cancellationToken;
        var records = await db.Set<DemoRegistrationRecord>().AsNoTracking().ToListAsync(ct);
        var rows = new List<DemoAccountResponse>();
        var live = await users.Users.AsNoTracking()
            .Where(u => u.UserRoles.Any(r => r.Role.Name == DemoAccess.Role))
            .Include(u => u.Claims).Include(u => u.UserRoles).ToListAsync(ct);
        var liveById = live.ToDictionary(x => x.Id);
        var recordIds = records.Select(r => r.Id).ToHashSet();
        // Support old live accounts that predate registration history.
        foreach (var user in live.Where(x => !recordIds.Contains(x.Id)))
        {
            var principal = Principal(user);
            if (Guid.TryParse(principal.FindFirst(DemoAccess.StoreClaim)?.Value, out var oldId))
                records.Add(new DemoRegistrationRecord(user.Id, oldId, user.UserName ?? "",
                    DemoAccessService.NormalizeMobile(principal.FindFirst(DemoAccess.PhoneClaim)?.Value), DemoAccess.GetExpiry(principal)));
        }
        var storeIds = records.Select(r => new StoreId(r.StoreId)).Distinct().ToList();
        var stores = await db.Set<Store>().AsNoTracking().Where(x => storeIds.Contains(x.Id)).ToListAsync(ct);
        var memberships = await db.Set<StoreUser>().AsNoTracking().Where(m => storeIds.Contains(m.StoreId)).ToListAsync(ct);
        var customers = await db.Set<Customer>().IgnoreQueryFilters().Where(x => storeIds.Contains(x.StoreId))
            .GroupBy(x => x.StoreId).Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync(ct);
        var invoices = await db.Set<Invoice>().IgnoreQueryFilters().Where(x => storeIds.Contains(x.StoreId))
            .GroupBy(x => x.StoreId).Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync(ct);
        var products = await db.Set<Product>().IgnoreQueryFilters().Where(x => storeIds.Contains(x.StoreId))
            .GroupBy(x => x.StoreId).Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        foreach (var r in records)
        {
            liveById.TryGetValue(r.Id, out var user);
            var store = stores.FirstOrDefault(x => x.Id.Value == r.StoreId);
            var owned = store is not null && DemoTrialStoreService.OwnsStore(store, r.Id);
            var expiry = user is null ? r.ExpiresAt : DemoAccess.GetExpiry(Principal(user));
            var membership = memberships.Where(m => m.UserId == r.Id).ToArray();
            var state = r.ConvertedAt != null ? DemoAccountState.Converted : user is null ? DemoAccountState.Deleted
                : expiry is null || user.UserRoles.Count != 1 || store is null || !store.IsActive ||
                  membership.Length != 1 || membership[0].StoreId.Value != r.StoreId || user.LockoutEnd > now
                  ? DemoAccountState.Blocked : expiry <= now ? DemoAccountState.Expired : DemoAccountState.Active;
            rows.Add(new(r.Id, r.Username, r.Mobile,
                new GetUserAccountResponse(r.Id, r.Username, "", null, null, DemoAccess.Role, false).CreatedAt,
                expiry, state, owned ? r.StoreId : null, owned ? store!.Name : null, owned ? store!.Slug : null, user is not null,
                owned ? customers.FirstOrDefault(x => x.Id.Value == r.StoreId)?.Count ?? 0 : 0,
                owned ? invoices.FirstOrDefault(x => x.Id.Value == r.StoreId)?.Count ?? 0 : 0,
                owned ? products.FirstOrDefault(x => x.Id.Value == r.StoreId)?.Count ?? 0 : 0,
                r.LastActivityAt, (DemoFollowUp)r.FollowUp));
        }
        return rows.OrderByDescending(x => x.CreatedAt).ToList();
    }

    private static ClaimsPrincipal Principal(AppUser user) => new(new ClaimsIdentity(user.Claims.Select(c => new Claim(c.ClaimType ?? "", c.ClaimValue ?? ""))));

    public async Task ManageAsync(Guid id, DemoAdminRequest request, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();
        var ct = cancellationToken;
        if (request.Operation is DemoAdminOperation.DeleteAccount or DemoAdminOperation.DeleteStore or DemoAdminOperation.DeleteAll)
        {
            var lifecycle = new DemoTrialLifecycleService(db, users, configuration);
            if (!await lifecycle.DeleteAsync(id, request.Operation != DemoAdminOperation.DeleteAccount,
                request.Operation == DemoAdminOperation.DeleteAll, automatic: false, ct))
                throw new InvalidOperationException("حساب یا فروشگاه آزمایشی معتبر یافت نشد.");
            return;
        }
        await using var gate = await DemoTrialLock.AcquireAsync(db, id, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var record = await db.Set<DemoRegistrationRecord>().FindAsync([id], ct)
            ?? throw new InvalidOperationException("سابقه ثبت‌نام یافت نشد.");
        if (request.Operation == DemoAdminOperation.FollowUp)
        {
            if (!Enum.IsDefined(request.FollowUp)) throw new InvalidOperationException("وضعیت نامعتبر است.");
            record.SetFollowUp((int)request.FollowUp);
        }
        else
        {
            if (record.ConvertedAt != null) throw new InvalidOperationException("فروشگاه قبلاً تبدیل شده است.");
            var user = await users.FindByIdAsync(id.ToString()) ?? throw new InvalidOperationException("حساب آزمایشی حذف شده است.");
            var roles = await users.GetRolesAsync(user);
            var claims = await users.GetClaimsAsync(user);
            var membership = await db.Set<StoreUser>().Where(m => m.UserId == id).ToListAsync(ct);
            var store = await db.Set<Store>().SingleOrDefaultAsync(s => s.Id == new StoreId(record.StoreId), ct);
            if (roles.Count != 1 || roles[0] != DemoAccess.Role || claims.Count(c => c.Type == DemoAccess.StoreClaim) != 1 ||
                claims.Count(c => c.Type == DemoAccess.ExpiryClaim) != 1 ||
                claims.Single(c => c.Type == DemoAccess.StoreClaim).Value != record.StoreId.ToString() ||
                membership.Count != 1 || membership[0].StoreId.Value != record.StoreId ||
                store is null || !DemoTrialStoreService.OwnsStore(store, id))
                throw new InvalidOperationException("مالکیت فروشگاه آزمایشی تأیید نشد.");
            switch (request.Operation)
            {
                case DemoAdminOperation.Extend:
                    var expiryClaim = claims.Single(c => c.Type == DemoAccess.ExpiryClaim);
                    var current = DemoAccess.GetExpiry(new ClaimsPrincipal(new ClaimsIdentity(claims))) ?? DateTimeOffset.UtcNow;
                    var expiry = (current > DateTimeOffset.UtcNow ? current : DateTimeOffset.UtcNow).AddDays(Math.Clamp(request.Days, 1, 30));
                    Check(await users.ReplaceClaimAsync(user, expiryClaim, new Claim(DemoAccess.ExpiryClaim, expiry.ToUnixTimeSeconds().ToString())));
                    record.Extend(expiry);
                    break;
                case DemoAdminOperation.Block:
                    Check(await users.SetLockoutEnabledAsync(user, true));
                    Check(await users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue));
                    break;
                case DemoAdminOperation.Unblock:
                    Check(await users.SetLockoutEndDateAsync(user, null));
                    break;
                case DemoAdminOperation.Convert:
                    var slug = request.StoreSlug?.Trim().ToLowerInvariant() ?? "";
                    var name = request.StoreName?.Trim() ?? "";
                    if (name.Length is < 1 or > 150 || slug.Length is < 3 or > 80 ||
                        !System.Text.RegularExpressions.Regex.IsMatch(slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$") ||
                        slug is "demo" or "default" || slug.StartsWith("trial-", StringComparison.Ordinal) ||
                        await db.Set<Store>().AnyAsync(s => s.Slug == slug, ct))
                        throw new InvalidOperationException("نام یا شناسه فروشگاه معتبر و یکتا نیست.");
                    var owner = await users.FindByNameAsync(request.OwnerUsername?.Trim() ?? "");
                    if (owner is null || owner.Id == id || !(await users.IsInRoleAsync(owner, BuiltinRoles.Owners)) ||
                        (await users.GetClaimsAsync(owner)).Any(c => c.Type == DemoAccess.StoreClaim || c.Type == DemoAccess.ExpiryClaim) ||
                        await users.IsInRoleAsync(owner, DemoAccess.Role) ||
                        await db.Set<StoreUser>().AnyAsync(m => m.StoreId == store.Id && m.UserId != id, ct) ||
                        await db.Set<DemoRegistrationRecord>().AnyAsync(r => r.StoreId == store.Id.Value && r.Id != id, ct))
                        throw new InvalidOperationException("یک حساب عادی با نقش مالک و مالکیت معتبر انتخاب کنید.");
                    db.RemoveRange(membership);
                    db.Set<StoreUser>().Add(StoreUser.Create(store.Id, owner.Id, false));
                    store.UpdateDetails(name, slug, null, null);
                    record.Convert();
                    Check(await users.DeleteAsync(user));
                    break;
                default: throw new InvalidOperationException("عملیات نامعتبر است.");
            }
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException("تغییر حساب آزمایشی ناموفق بود.");
    }
}
