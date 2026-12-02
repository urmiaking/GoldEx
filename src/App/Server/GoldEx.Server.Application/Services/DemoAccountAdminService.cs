using System.Security.Claims;
using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Sdk.Server.Application.Abstractions;
using GoldEx.Sdk.Server.Domain.Entities.Identity;
using GoldEx.Server.Domain.StoreAggregate;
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
    public async Task<List<DemoAccountResponse>> GetListAsync(CancellationToken cancellationToken = default)
    {
        if (!userContext.IsInRole(BuiltinRoles.Administrators))
            throw new UnauthorizedAccessException();

        if (!Guid.TryParse(configuration["Demo:StoreId"], out var storeId) || storeId == Guid.Empty
            || !await db.Set<Store>().AsNoTracking().AnyAsync(s => s.Id == new StoreId(storeId) && s.Slug == "demo", cancellationToken))
            return [];

        var archived = await db.Set<DemoRegistrationRecord>().AsNoTracking()
            .Where(x => x.StoreId == storeId).ToListAsync(cancellationToken);
        var rows = archived.ToDictionary(x => x.Id, x => ToRow(x.Id, x.Username, x.Mobile, x.ExpiresAt, DemoAccountState.Deleted));
        var live = await users.Users.AsNoTracking()
            .Where(u => u.UserRoles.Any(r => r.Role.Name == DemoAccess.Role)
                && u.Claims.Any(c => c.ClaimType == DemoAccess.StoreClaim && c.ClaimValue == storeId.ToString()))
            .Include(u => u.Claims).Include(u => u.UserRoles).ToListAsync(cancellationToken);
        var liveIds = live.Select(u => u.Id).ToList();
        var memberships = await db.Set<StoreUser>().AsNoTracking().Where(m => liveIds.Contains(m.UserId))
            .ToListAsync(cancellationToken);
        var byUser = memberships.ToLookup(m => m.UserId);
        var now = DateTimeOffset.UtcNow;
        foreach (var user in live)
        {
            var principal = new ClaimsPrincipal(new ClaimsIdentity(user.Claims.Select(c => new Claim(c.ClaimType ?? "", c.ClaimValue ?? ""))));
            var expiry = DemoAccess.GetExpiry(principal);
            var mobile = DemoAccessService.NormalizeMobile(principal.FindFirst(DemoAccess.PhoneClaim)?.Value);
            var membership = byUser[user.Id].ToArray();
            var state = expiry is null || user.UserRoles.Count != 1 || membership.Length != 1
                || membership[0].StoreId.Value != storeId || user.LockoutEnd > now
                ? DemoAccountState.Blocked : expiry <= now ? DemoAccountState.Expired : DemoAccountState.Active;
            rows[user.Id] = ToRow(user.Id, user.UserName ?? "", mobile, expiry, state);
        }
        return rows.Values.OrderByDescending(x => x.CreatedAt).ToList();
    }

    private static DemoAccountResponse ToRow(Guid id, string username, string? mobile, DateTimeOffset? expiry, DemoAccountState state)
        => new(id, username, mobile,
            new GetUserAccountResponse(id, username, "", null, null, DemoAccess.Role, false).CreatedAt, expiry, state);
}
