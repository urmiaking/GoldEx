using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json.Serialization;
using GoldEx.Sdk.Server.Domain.Entities.Identity;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Constants;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GoldEx.Server.Application.Services;

public sealed record DemoCredentials(string UserName, string Password, DateTimeOffset ExpiresAt);
public sealed record DemoSession(Guid StoreId, string Slug, DateTimeOffset ExpiresAt, bool IsTrial = false);
public sealed record DemoAccountStatus(bool IsRestricted, DemoSession? Session);

/// <summary>Demo accounts are real, isolated Identity users. Unverified contact numbers are never login identifiers.</summary>
public sealed class DemoAccessService(
    GoldExDbContext db,
    UserManager<AppUser> users,
    IConfiguration configuration,
    DemoCaptchaService captchaService)
{
    public bool Enabled => configuration.GetValue<bool>("Demo:Enabled");
    public string Host => configuration["Demo:Host"] ?? "demo.goldexsoft.ir";
    public int DurationDays => Math.Clamp(configuration.GetValue("Demo:DurationDays", 7), 1, 30);
    public string? SiteKey => configuration["Turnstile:SiteKey"];

    public bool IsHost(string host) => string.Equals(host, Host, StringComparison.OrdinalIgnoreCase);

    public async Task<Store?> GetStoreAsync(CancellationToken ct = default)
    {
        if (!Enabled || !Guid.TryParse(configuration["Demo:StoreId"], out var id) || id == Guid.Empty)
            return null;
        return await db.Set<Store>().AsNoTracking().SingleOrDefaultAsync(
            s => s.Id == new StoreId(id) && s.Slug == "demo" && s.IsActive, ct);
    }

    public async Task<DemoAccountStatus> GetStatusAsync(AppUser user, string host, CancellationToken ct = default)
    {
        var roles = await users.GetRolesAsync(user);
        var claims = await users.GetClaimsAsync(user);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims));
        var restricted = roles.Contains(DemoAccess.Role) || DemoAccess.IsDemo(principal);
        if (!restricted)
            return new(false, null);

        var expiry = DemoAccess.GetExpiry(principal);
        if (!Enabled || !IsHost(host) || roles.Count != 1 || !roles.Contains(DemoAccess.Role)
            || claims.Count(c => c.Type == DemoAccess.StoreClaim) != 1 || claims.Count(c => c.Type == DemoAccess.ExpiryClaim) != 1 || expiry is null || expiry <= DateTimeOffset.UtcNow
            || user.LockoutEnd > DateTimeOffset.UtcNow
            || !Guid.TryParse(principal.FindFirst(DemoAccess.StoreClaim)?.Value, out var storeId))
            return new(true, null);

        var template = await GetStoreAsync(ct);
        if (template is null) return new(true, null);
        var store = await db.Set<Store>().AsNoTracking().SingleOrDefaultAsync(s => s.Id == new StoreId(storeId) && s.IsActive, ct);
        if (store is null) return new(true, null);
        var isTrial = DemoTrialStoreService.OwnsStore(store, user.Id)
            && await db.Set<DemoRegistrationRecord>().AnyAsync(r => r.Id == user.Id && r.StoreId == storeId && r.ConvertedAt == null, ct);
        if (!isTrial && store.Id != template.Id) return new(true, null);

        // Fail closed if somebody accidentally assigns a demo account to a real store.
        var memberships = await db.Set<StoreUser>().AsNoTracking()
            .Where(m => m.UserId == user.Id).Select(m => m.StoreId).ToListAsync(ct);
        if (memberships.Count != 1 || memberships[0] != store.Id || (isTrial && await db.Set<StoreUser>().AnyAsync(m => m.StoreId == store.Id && m.UserId != user.Id, ct)))
            return new(true, null);

        return new(true, new DemoSession(storeId, store.Slug, expiry.Value, isTrial));
    }

    public async Task<DemoSession?> ValidatePrincipalAsync(ClaimsPrincipal principal, string host, CancellationToken ct)
    {
        if (!principal.IsInRole(DemoAccess.Role) || DemoAccess.GetExpiry(principal) is not { } ticketExpiry
            || ticketExpiry <= DateTimeOffset.UtcNow)
            return null;
        var user = await users.GetUserAsync(principal);
        if (user is null)
            return null;
        var status = await GetStatusAsync(user, host, ct);
        if (status.Session is not { } session) return null;
        if (principal.FindFirst(DemoAccess.StoreClaim)?.Value != session.StoreId.ToString())
        {
            // A still-valid legacy ticket may follow its own migrated account, never another workspace.
            var template = await GetStoreAsync(ct);
            if (!session.IsTrial || template is null || principal.FindFirst(DemoAccess.StoreClaim)?.Value != template.Id.Value.ToString())
                return null;
        }
        return session;
    }

    public static string? NormalizeMobile(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Length > 32)
            return null;
        var value = string.Concat(input.Trim().Where(c => !char.IsWhiteSpace(c) && c != '-')
            .Select(c => c is >= '۰' and <= '۹' ? (char)('0' + c - '۰')
                : c is >= '٠' and <= '٩' ? (char)('0' + c - '٠') : c));
        if (value.StartsWith("+98", StringComparison.Ordinal))
            value = "0" + value[3..];
        else if (value.StartsWith("0098", StringComparison.Ordinal))
            value = "0" + value[4..];
        return value.Length == 11 && value.StartsWith("09", StringComparison.Ordinal)
            && value.All(c => c is >= '0' and <= '9') ? value : null;
    }

    public async Task<DemoCredentials?> CreateAsync(string? input, string? captchaId, string? answer, string session, string host, CancellationToken ct)
    {
        var mobile = NormalizeMobile(input);
        if (!Enabled || !IsHost(host) || !captchaService.Verify(captchaId, answer, session, "register") || mobile is null)
            return null;
        if (await GetStoreAsync(ct) is null)
            return null;

        var username = "demo_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(10)).ToLowerInvariant();
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        var expiry = DateTimeOffset.UtcNow.AddDays(DurationDays);
        var user = new AppUser("کاربر آزمایشی", username);
        // Do not populate AppUser.PhoneNumber: the public phone login would then trust an unverified number.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var store = await new DemoTrialStoreService(db).CreateAsync(user.Id, ct);
        Ensure(await users.CreateAsync(user, password));
        Ensure(await users.AddToRoleAsync(user, DemoAccess.Role));
        Ensure(await users.AddClaimsAsync(user, [
            new Claim(DemoAccess.StoreClaim, store.Id.Value.ToString()),
            new Claim(DemoAccess.ExpiryClaim, expiry.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(DemoAccess.PhoneClaim, mobile)
        ]));
        db.Set<StoreUser>().Add(StoreUser.Create(store.Id, user.Id, isDefault: true));
        db.Set<DemoRegistrationRecord>().Add(new DemoRegistrationRecord(user.Id, store.Id.Value, username, mobile, expiry));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(username, password, expiry);
    }

    // Called by the background lifecycle with no user HTTP context. Migrates only active legacy accounts.
    public async Task<bool> MigrateLegacyAsync(Guid userId, CancellationToken ct)
    {
        await using var gate = await DemoTrialLock.AcquireAsync(db, userId, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var template = await GetStoreAsync(ct);
        if (template is null) return false;
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null || user.UserName?.StartsWith("demo_") != true) return false;
        var roles = await users.GetRolesAsync(user);
        var claims = await users.GetClaimsAsync(user);
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims));
        var expiry = DemoAccess.GetExpiry(principal);
        if (roles.Count != 1 || !roles.Contains(DemoAccess.Role) || claims.Count(c => c.Type == DemoAccess.StoreClaim) != 1 || claims.Count(c => c.Type == DemoAccess.ExpiryClaim) != 1 || expiry is null || expiry <= DateTimeOffset.UtcNow
            || user.LockoutEnd > DateTimeOffset.UtcNow
            || claims.Count(c => c.Type == DemoAccess.StoreClaim) != 1
            || claims.Count(c => c.Type == DemoAccess.ExpiryClaim) != 1
            || principal.FindFirst(DemoAccess.StoreClaim)?.Value != template.Id.Value.ToString()) return false;
        var memberships = await db.Set<StoreUser>().Where(x => x.UserId == userId).ToListAsync(ct);
        if (memberships.Count != 1 || memberships[0].StoreId != template.Id) return false;
        var record = await db.Set<DemoRegistrationRecord>().FindAsync([userId], ct);
        if (record is not null && record.StoreId != template.Id.Value) return false;
        var store = await new DemoTrialStoreService(db).CreateAsync(userId, ct);
        var newExpiry = DateTimeOffset.UtcNow.AddDays(DurationDays);
        db.Remove(memberships[0]);
        db.Set<StoreUser>().Add(StoreUser.Create(store.Id, userId, true));
        if (record is null)
            db.Set<DemoRegistrationRecord>().Add(new DemoRegistrationRecord(userId, store.Id.Value, user.UserName!,
                NormalizeMobile(principal.FindFirst(DemoAccess.PhoneClaim)?.Value), newExpiry));
        else record.AssignTrial(store.Id.Value, newExpiry);
        Ensure(await users.ReplaceClaimAsync(user, principal.FindFirst(DemoAccess.StoreClaim)!, new Claim(DemoAccess.StoreClaim, store.Id.Value.ToString())));
        Ensure(await users.ReplaceClaimAsync(user, principal.FindFirst(DemoAccess.ExpiryClaim)!, new Claim(DemoAccess.ExpiryClaim, newExpiry.ToUnixTimeSeconds().ToString())));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException("Could not provision demo account.");
    }
}