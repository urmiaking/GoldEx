using System.Data;
using System.Globalization;
using System.Security.Claims;
using GoldEx.Sdk.Server.Domain.Entities.Identity;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Constants;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GoldEx.Server.Application.BackgroundServices;

/// <summary>Deletes only expired identities belonging exclusively to the configured demo store.</summary>
public sealed class DemoAccountCleanupService(
    IServiceScopeFactory scopes,
    ILogger<DemoAccountCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try { await CleanupAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception ex) { logger.LogWarning(ex, "Demo account cleanup cycle failed"); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task CleanupAsync(CancellationToken ct)
    {
        Guid storeId;
        List<Guid> candidates;
        var now = DateTimeOffset.UtcNow;
        using (var scope = scopes.CreateScope())
        {
            var demo = scope.ServiceProvider.GetRequiredService<DemoAccessService>();
            var store = await demo.GetStoreAsync(ct);
            if (store is null) return;
            storeId = store.Id.Value;
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var expiries = await users.Users.AsNoTracking()
                .Where(u => u.UserName != null && u.UserName.StartsWith("demo_")
                    && u.UserRoles.Any(r => r.Role.Name == DemoAccess.Role))
                .SelectMany(u => u.Claims.Where(c => c.ClaimType == DemoAccess.ExpiryClaim),
                    (u, c) => new { u.Id, c.ClaimValue })
                .ToListAsync(ct);
            candidates = expiries.Where(x => IsExpired(x.ClaimValue, now))
                .Select(x => x.Id).Distinct().ToList();
        }

        var deleted = 0;
        foreach (var id in candidates)
        {
            ct.ThrowIfCancellationRequested();
            try { if (await DeleteIfExpiredAsync(id, storeId, ct)) deleted++; }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) { logger.LogWarning(ex, "Could not clean up demo account {UserId}", id); }
        }
        if (deleted > 0)
            logger.LogInformation("Removed {Count} expired demo accounts", deleted);
    }

    private async Task<bool> DeleteIfExpiredAsync(Guid id, Guid storeId, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GoldExDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var demo = scope.ServiceProvider.GetRequiredService<DemoAccessService>();

        // Recheck under a serializable transaction to protect concurrent role, membership and expiry changes.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var configuredStore = await demo.GetStoreAsync(ct);
        if (configuredStore is null || configuredStore.Id.Value != storeId) return false;
        var user = await users.Users.SingleOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return false;
        var roles = await users.GetRolesAsync(user);
        var claims = await users.GetClaimsAsync(user);
        var memberships = await db.Set<StoreUser>().Where(m => m.UserId == id).ToListAsync(ct);
        if (!CanDelete(user.UserName, roles, claims, memberships.Select(m => m.StoreId.Value).ToArray(),
                storeId, DateTimeOffset.UtcNow))
            return false;

        // Preserve the registration before deleting credentials. Existing accounts predating
        // the history table are archived in the same transaction as identity deletion.
        if (!await db.Set<DemoRegistrationRecord>().AnyAsync(x => x.Id == user.Id, ct))
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims));
            var mobile = DemoAccessService.NormalizeMobile(principal.FindFirst(DemoAccess.PhoneClaim)?.Value);
            db.Set<DemoRegistrationRecord>().Add(new DemoRegistrationRecord(user.Id, storeId, user.UserName!, mobile, DemoAccess.GetExpiry(principal)));
        }

        db.Set<StoreUser>().RemoveRange(memberships);
        var result = await users.DeleteAsync(user);
        if (!result.Succeeded)
            throw new InvalidOperationException("Identity refused demo account deletion.");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public static bool CanDelete(string? username, IEnumerable<string> roles, IEnumerable<Claim> claims,
        IReadOnlyCollection<Guid> memberships, Guid storeId, DateTimeOffset now)
    {
        if (storeId == Guid.Empty || username?.StartsWith("demo_", StringComparison.Ordinal) != true
            || !roles.SequenceEqual(new[] { DemoAccess.Role })
            || memberships.Count != 1 || memberships.Single() != storeId)
            return false;
        var storeClaims = claims.Where(c => c.Type == DemoAccess.StoreClaim).ToArray();
        var expiryClaims = claims.Where(c => c.Type == DemoAccess.ExpiryClaim).ToArray();
        return storeClaims.Length == 1 && Guid.TryParse(storeClaims[0].Value, out var claimedStore)
            && claimedStore == storeId && expiryClaims.Length == 1 && IsExpired(expiryClaims[0].Value, now);
    }

    private static bool IsExpired(string? value, DateTimeOffset now)
        => long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            && seconds > 0 && seconds <= now.ToUnixTimeSeconds();
}