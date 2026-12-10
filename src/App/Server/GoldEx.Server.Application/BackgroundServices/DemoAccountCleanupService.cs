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
        List<Guid> candidates;
        using (var scope = scopes.CreateScope())
        {
            var demo = scope.ServiceProvider.GetRequiredService<DemoAccessService>();
            if (await demo.GetStoreAsync(ct) is null) return;
            var db = scope.ServiceProvider.GetRequiredService<GoldExDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var active = await users.Users.AsNoTracking().Where(u => u.UserName != null &&
                u.UserName.StartsWith("demo_") && u.UserRoles.Any(r => r.Role.Name == DemoAccess.Role))
                .Select(u => u.Id).ToListAsync(ct);
            var archived = await db.Set<DemoRegistrationRecord>().Select(r => r.Id).ToListAsync(ct);
            candidates = active.Union(archived).ToList();
        }
        foreach (var id in candidates)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using (var scope = scopes.CreateScope())
                {
                    var demo = scope.ServiceProvider.GetRequiredService<DemoAccessService>();
                    if (await demo.MigrateLegacyAsync(id, ct)) continue;
                }
                using var cleanupScope = scopes.CreateScope();
                var services = cleanupScope.ServiceProvider;
                var lifecycle = new DemoTrialLifecycleService(services.GetRequiredService<GoldExDbContext>(),
                    services.GetRequiredService<UserManager<AppUser>>(),
                    services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>());
                await lifecycle.DeleteAsync(id, purgeStore: true, eraseHistory: false, automatic: true, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) { logger.LogWarning(ex, "Could not process demo registration {UserId}", id); }
        }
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