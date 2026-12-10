using GoldEx.Server.Application.Services;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Domain.VitrineCollectionAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.DTOs.Vitrine;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace GoldEx.Tests.Server.Application.Services;

[TestFixture]
public class VitrineCollectionServiceTester
{
    [Test]
    public async Task ManagedCollections_AreScopedAndReorderPersists()
    {
        var firstStore = Store.Create("First", "first");
        firstStore.SetModules(false, false, true);
        var first = firstStore.Id.Value;
        var second = Guid.NewGuid();
        var context = new Mock<IStoreContext>();
        context.SetupGet(x => x.StoreId).Returns(first);
        var options = new DbContextOptionsBuilder<GoldExDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new GoldExDbContext(options, context.Object);
        var other = VitrineCollection.Create(new StoreId(second), 0);
        other.Update("Other", "same", null, null, true);
        db.Add(firstStore);
        db.Add(other);
        await db.SaveChangesAsync();

        // Collection management uses the scoped EF context; these repositories are unused here.
        var service = new VitrineService(null!, null!, null!, null!, null!, db);
        await service.SaveCollectionAsync(new SaveVitrineCollectionRequest(null, "One", "same", null, null, true));
        await service.SaveCollectionAsync(new SaveVitrineCollectionRequest(null, "Two", "two", null, null, false));
        var rows = await service.GetCollectionsAsync(null);
        Assert.That(rows.Select(x => x.Title), Is.EqualTo(new[] { "One", "Two" }));
        var ids = rows.Select(x => x.Id).Reverse().ToList();
        await service.ReorderCollectionsAsync(ids);
        Assert.That((await service.GetCollectionsAsync(null)).Select(x => x.Id), Is.EqualTo(ids));
        Assert.That((await db.Set<VitrineCollection>().IgnoreQueryFilters().SingleAsync(x => x.Id == other.Id)).DisplayOrder, Is.Zero);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReorderCollectionsAsync([ids[0], other.Id]));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.SaveCollectionAsync(new SaveVitrineCollectionRequest(null, "Duplicate", "same", null, null, true)));
        await service.DeleteCollectionAsync(ids[0]);
        Assert.That((await service.GetCollectionsAsync(null)).Count, Is.EqualTo(1));
        Assert.That(await db.Set<VitrineCollection>().IgnoreQueryFilters().AnyAsync(x => x.Id == other.Id), Is.True);
    }
}
