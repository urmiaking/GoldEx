using GoldEx.Sdk.Common.Exceptions;
using GoldEx.Server.Domain.ProductAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Domain.VitrineCollectionAggregate;
using GoldEx.Shared.DTOs.Vitrine;
using GoldEx.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace GoldEx.Server.Application.Services;

internal partial class VitrineService
{
    public async Task<List<VitrineCollectionDto>> GetCollectionsAsync(string? storeSlug, CancellationToken cancellationToken = default)
    {
        await Semaphore.WaitAsync(cancellationToken);
        try
        {
            var isPublic = storeSlug != null;
            StoreId storeId;
            if (isPublic)
            {
                var store = await ResolveStoreAsync(storeSlug, cancellationToken);
                if (store == null) return [];
                storeId = store.Id;
            }
            else
            {
                storeId = dbContext.CurrentStoreId;
                await StoreModuleAccess.RequireAsync(dbContext, storeId, StoreModule.Vitrine, cancellationToken);
            }

            var collections = await dbContext.Set<VitrineCollection>().IgnoreQueryFilters().AsNoTracking()
                .Where(c => c.StoreId == storeId && (!isPublic || c.IsActive))
                .OrderBy(c => c.DisplayOrder).ThenBy(c => c.Title).ThenBy(c => c.Id).ToListAsync(cancellationToken);
            var ids = collections.Select(c => c.Id).ToList();
            var links = await (from l in dbContext.Set<ProductVitrineCollection>().IgnoreQueryFilters().AsNoTracking()
                               join p in dbContext.Set<Product>().IgnoreQueryFilters().AsNoTracking() on l.ProductId equals p.Id
                               where l.StoreId == storeId && p.StoreId == storeId && ids.Contains(l.CollectionId)
                                 && (!isPublic || (p.ShowInVitrine && (p.ProductType == ProductType.Gold || p.ProductType == ProductType.Jewelry)))
                               select new { l.CollectionId, l.ProductId }).ToListAsync(cancellationToken);
            var grouped = links.ToLookup(l => l.CollectionId, l => l.ProductId.Value);
            return collections.Select(c => new VitrineCollectionDto(c.Id, c.Title, c.Slug, c.Description,
                c.CoverImageUrl, c.IsActive, c.DisplayOrder, grouped[c.Id].ToList())).ToList();
        }
        finally { Semaphore.Release(); }
    }

    public async Task SaveCollectionAsync(SaveVitrineCollectionRequest request, CancellationToken cancellationToken = default)
    {
        await Semaphore.WaitAsync(cancellationToken);
        try
        {
            await StoreModuleAccess.RequireAsync(dbContext, dbContext.CurrentStoreId, StoreModule.Vitrine, cancellationToken);
            var title = request.Title?.Trim() ?? "";
            var slug = request.Slug?.Trim().ToLowerInvariant() ?? "";
            var description = request.Description?.Trim();
            var cover = request.CoverImageUrl?.Trim();
            if (title.Length is < 1 or > 100 || slug.Length is < 1 or > 100 ||
                !Regex.IsMatch(slug, "^[a-z0-9]+(?:-[a-z0-9]+)*$") || description?.Length > 2000 ||
                cover?.Length > 500 || (!string.IsNullOrEmpty(cover) && !Regex.IsMatch(cover, @"^/uploads/products/[a-fA-F0-9-]+\.(jpg|jpeg|png|webp|gif)$")))
                throw new InvalidOperationException("نام، آدرس لاتین یا تصویر کالکشن معتبر نیست.");
            var set = dbContext.Set<VitrineCollection>();
            if (await set.AnyAsync(c => c.Slug == slug && c.Id != request.Id, cancellationToken))
                throw new InvalidOperationException("این آدرس قبلاً استفاده شده است.");
            VitrineCollection collection;
            if (request.Id.HasValue)
                collection = await set.FirstOrDefaultAsync(c => c.Id == request.Id.Value, cancellationToken)
                    ?? throw new NotFoundException("کالکشن یافت نشد.");
            else
            {
                var order = await set.Select(c => (int?)c.DisplayOrder).MaxAsync(cancellationToken) ?? -1;
                collection = VitrineCollection.Create(dbContext.CurrentStoreId, order + 1);
                set.Add(collection);
            }
            collection.Update(title, slug, description, cover, request.IsActive);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally { Semaphore.Release(); }
    }

    public async Task DeleteCollectionAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await Semaphore.WaitAsync(cancellationToken);
        try
        {
            await StoreModuleAccess.RequireAsync(dbContext, dbContext.CurrentStoreId, StoreModule.Vitrine, cancellationToken);
            var collection = await dbContext.Set<VitrineCollection>().FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                ?? throw new NotFoundException("کالکشن یافت نشد.");
            dbContext.Remove(collection);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally { Semaphore.Release(); }
    }

    public async Task ReorderCollectionsAsync(List<Guid> ids, CancellationToken cancellationToken = default)
    {
        await Semaphore.WaitAsync(cancellationToken);
        try
        {
            await StoreModuleAccess.RequireAsync(dbContext, dbContext.CurrentStoreId, StoreModule.Vitrine, cancellationToken);
            var rows = await dbContext.Set<VitrineCollection>().ToListAsync(cancellationToken);
            if (ids.Count != rows.Count || ids.Distinct().Count() != rows.Count ||
                rows.Any(c => !ids.Contains(c.Id)))
                throw new InvalidOperationException("فهرست کالکشن‌ها تغییر کرده است؛ دوباره بارگذاری کنید.");
            var order = ids.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
            foreach (var row in rows) row.MoveTo(order[row.Id]);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        finally { Semaphore.Release(); }
    }

    private async Task UpdateCollectionMembershipAsync(Product product, List<Guid> ids, CancellationToken cancellationToken)
    {
        var desired = ids.Distinct().ToList();
        if (product.ProductType is not (ProductType.Gold or ProductType.Jewelry) && desired.Count > 0)
            throw new InvalidOperationException("کالکشن فقط برای طلا و جواهر قابل انتخاب است.");
        if (await dbContext.Set<VitrineCollection>().CountAsync(c => desired.Contains(c.Id), cancellationToken) != desired.Count)
            throw new InvalidOperationException("کالکشن انتخاب‌شده معتبر نیست.");
        var set = dbContext.Set<ProductVitrineCollection>();
        var existing = await set.Where(l => l.ProductId == product.Id).ToListAsync(cancellationToken);
        set.RemoveRange(existing.Where(l => !desired.Contains(l.CollectionId)));
        var current = existing.Select(l => l.CollectionId).ToHashSet();
        set.AddRange(desired.Where(id => !current.Contains(id)).Select(id =>
            ProductVitrineCollection.Create(product.StoreId, product.Id, id)));
    }
}
