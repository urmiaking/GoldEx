using GoldEx.Server.Domain.Common;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.ProductAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GoldEx.Server.Infrastructure;

/// <summary>Only tenant-owned roots and their owned children may be mutated by a trial request.</summary>
internal static class TrialWriteGuard
{
    public static void Validate(GoldExDbContext db, StoreId storeId)
    {
        var changes = db.ChangeTracker.Entries().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        foreach (var entry in changes)
        {
            if (entry.Entity is GoldEx.Server.Domain.PriceProviderMappingAggregate.StorePriceProviderOverride)
                throw new UnauthorizedAccessException("Trial stores cannot customize market price providers.");
            if (!BelongsToStore(db, entry, storeId, new HashSet<object>(ReferenceEqualityComparer.Instance)))
                throw new UnauthorizedAccessException("Trial writes must belong to the current workspace.");
        }
        CheckQuota<Customer>(db, changes, 50);
        CheckQuota<Invoice>(db, changes, 100);
        CheckQuota<Product>(db, changes, 200);
    }

    private static bool BelongsToStore(GoldExDbContext db, EntityEntry entry, StoreId storeId, HashSet<object> visiting)
    {
        var scoped = entry.Entity is IStoreFiltered;
        var ownership = entry.Metadata.FindOwnership();
        if (!scoped && ownership is null) return false;
        if (scoped)
        {
            if (entry.Property(nameof(IStoreFiltered.StoreId)).CurrentValue is not StoreId current || current != storeId)
                return false;
            if (entry.State != EntityState.Added)
            {
                if (entry.Property(nameof(IStoreFiltered.StoreId)).OriginalValue is not StoreId original || original != storeId)
                    return false;
                // Includes unchanged principals attached from a detached graph.
                var values = entry.GetDatabaseValues();
                if (values is null || values[nameof(IStoreFiltered.StoreId)] is not StoreId persisted || persisted != storeId)
                    return false;
            }
        }
        if (!visiting.Add(entry.Entity)) return scoped;
        try
        {
            foreach (var fk in entry.Metadata.GetForeignKeys())
            {
                var principalType = fk.PrincipalEntityType;
                if (!fk.IsOwnership && !typeof(IStoreFiltered).IsAssignableFrom(principalType.ClrType) && !principalType.IsOwned())
                    continue;
                var keys = fk.Properties.Select(p => entry.Property(p.Name).CurrentValue).ToArray();
                if (keys.Any(x => x is null))
                {
                    if (fk.IsOwnership) return false;
                    continue;
                }
                var principal = db.ChangeTracker.Entries().FirstOrDefault(e => e.Metadata == principalType &&
                    fk.PrincipalKey.Properties.Select(p => e.Property(p.Name).CurrentValue).SequenceEqual(keys));
                if (principal is null && !principalType.IsOwned() && fk.PrincipalKey == principalType.FindPrimaryKey())
                {
                    var entity = db.Find(principalType.ClrType, keys);
                    if (entity is not null) principal = db.Entry(entity);
                }
                if (principal is null || !BelongsToStore(db, principal, storeId, visiting)) return false;
            }
            return true;
        }
        finally { visiting.Remove(entry.Entity); }
    }

    private static void CheckQuota<TEntity>(GoldExDbContext db, EntityEntry[] changes, int limit) where TEntity : class, IStoreFiltered
    {
        var added = changes.Count(e => e.Entity is TEntity && e.State == EntityState.Added);
        if (added != 0 && db.Set<TEntity>().Count() + added > limit)
            throw new InvalidOperationException($"سقف ثبت اطلاعات در فروشگاه آزمایشی ({limit}) تکمیل شده است.");
    }
}
