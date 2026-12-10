using GoldEx.Server.Application.Services;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Services.Abstractions;
using GoldEx.Sdk.Server.Application.Exceptions;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace GoldEx.Tests.Server.Application.Services;

[TestFixture]
public class StoreModuleAccessTester
{
    [Test]
    public async Task EntitlementsAreIndependentAndDemosNeverEnabled()
    {
        var opts = new DbContextOptionsBuilder<GoldExDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using var db = new GoldExDbContext(opts, new Mock<IStoreContext>().Object);
        var paid = Store.Create("Paid", "paid");
        var other = Store.Create("Other", "other");
        var demo = Store.Create("Demo", "demo");
        var trial = Store.Create("Trial", $"trial-{Guid.NewGuid():N}");
        paid.SetModules(true, false, true);
        demo.SetModules(true, true, true);
        trial.SetModules(true, true, true);
        db.AddRange(paid, other, demo, trial);
        await db.SaveChangesAsync();

        Assert.That(await StoreModuleAccess.IsEnabledAsync(db, paid.Id, StoreModule.SmartTray), Is.True);
        Assert.That(await StoreModuleAccess.IsEnabledAsync(db, paid.Id, StoreModule.Ai), Is.False);
        Assert.That(await StoreModuleAccess.IsEnabledAsync(db, paid.Id, StoreModule.Vitrine), Is.True);
        foreach (var store in new[] { other, demo, trial })
            foreach (var module in Enum.GetValues<StoreModule>())
                Assert.That(await StoreModuleAccess.IsEnabledAsync(db, store.Id, module), Is.False);
        Assert.That(await StoreModuleAccess.IsEnabledAsync(db, null, StoreModule.Ai), Is.False);
        await Assert.ThrowsAsync<ForbiddenException>(async () => await StoreModuleAccess.RequireAsync(db, paid.Id, StoreModule.Ai));

        paid.SetModules(false, true, false);
        await db.SaveChangesAsync();
        Assert.That(await StoreModuleAccess.IsEnabledAsync(db, paid.Id, StoreModule.SmartTray), Is.False);
        Assert.That(await StoreModuleAccess.IsEnabledAsync(db, paid.Id, StoreModule.Ai), Is.True);
        paid.SetActive(false);
        await db.SaveChangesAsync();
        Assert.That(await StoreModuleAccess.IsEnabledAsync(db, paid.Id, StoreModule.Ai), Is.False);
    }
}