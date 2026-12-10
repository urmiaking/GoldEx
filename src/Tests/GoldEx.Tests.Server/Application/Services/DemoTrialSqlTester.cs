using System.Security.Claims;
using GoldEx.Sdk.Server.Domain.Entities.Identity;
using GoldEx.Sdk.Server.Infrastructure.Common;
using GoldEx.Server.Application.Seeders;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.FinancialAccountAggregate;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Domain.ProductAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Extensions;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Constants;
using GoldEx.Shared.Enums;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GoldEx.Tests.Server.Application.Services;

public sealed class DemoTrialSqlTester
{
    [Test]
    [Platform("Win")]
    public async Task CleanTrial_EnforcesIsolation_AndPurgesOnlyItsWorkspace()
    {
        var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "AGENTS.md"))) root = root.Parent;
        Assert.That(root, Is.Not.Null);
        var serverRoot = Path.Combine(root!.FullName, "src/App/Server/GoldEx.Server");
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = "GoldEx.Server", EnvironmentName = "Development", ContentRootPath = serverRoot,
            WebRootPath = Path.Combine(serverRoot, "wwwroot")
        });
        builder.Logging.ClearProviders();
        var database = "GoldEx_DemoTrialTest_" + Guid.NewGuid().ToString("N");
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:GoldEx"] = $"Server=(localdb)\\MSSQLLocalDB;Database={database};Integrated Security=True;TrustServerCertificate=True",
            ["Demo:Enabled"] = "true"
        });
        await using var app = builder.ConfigureServices();
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<GoldExDbContext>();
        var context = services.GetRequiredService<StoreContext>();
        var accessor = services.GetRequiredService<IHttpContextAccessor>();
        try
        {
            await db.Database.MigrateAsync();
            context.SetStore(Guid.Empty, "default");
            db.AddRange(PriceUnit.Create("تومان", UnitType.TMN, true), PriceUnit.Create("طلای ۱۸ عیار", UnitType.Gold18K, false));
            await db.SaveChangesAsync();
            await ActivatorUtilities.CreateInstance<LedgerAccountDbSeeder>(services).SeedAsync(new DbSeedContext());
            await ActivatorUtilities.CreateInstance<SettingsDbSeeder>(services).SeedAsync(new DbSeedContext());
            var template = Store.Create("Demo", "demo");
            db.Add(template);
            await db.SaveChangesAsync();
            builder.Configuration["Demo:StoreId"] = template.Id.Value.ToString();

            var id = Guid.CreateVersion7();
            var trial = await new DemoTrialStoreService(db).CreateAsync(id, default);
            var other = await new DemoTrialStoreService(db).CreateAsync(Guid.CreateVersion7(), default);
            db.Add(new DemoRegistrationRecord(id, trial.Id.Value, "demo_test", "09120000000", DateTimeOffset.UtcNow.AddDays(7)));
            var outsider = Customer.Create(CustomerType.RetailCustomer, "Other", "0010000001", null, null, null, null, other.Id);
            db.Add(outsider);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            context.SetStore(trial.Id.Value, trial.Slug);
            Assert.That(await db.Set<Customer>().CountAsync(), Is.Zero);
            Assert.That(await db.Set<Product>().CountAsync(), Is.Zero);
            Assert.That(await db.Set<Invoice>().CountAsync(), Is.Zero);
            Assert.That(await db.Set<FinancialAccount>().CountAsync(), Is.EqualTo(2));

            accessor.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Role, DemoAccess.Role)], "test")) };
            accessor.HttpContext.Items[DemoAccess.TrialStoreItem] = trial.Id.Value;
            var own = Customer.Create(CustomerType.RetailCustomer, "Own", "0010000002", null, null, null, null, trial.Id);
            db.Add(own);
            await db.SaveChangesAsync();
            Assert.That(await db.Set<Customer>().CountAsync(), Is.EqualTo(1));
            db.ChangeTracker.Clear();
            var malicious = Customer.Create(CustomerType.RetailCustomer, "Forbidden", "0010000003", null, null, null, null, other.Id);
            db.Add(malicious);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () => await db.SaveChangesAsync());
            db.ChangeTracker.Clear();
            var foreign = await db.Set<Customer>().IgnoreQueryFilters().SingleAsync(x => x.Id == outsider.Id);
            db.Remove(foreign);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () => await db.SaveChangesAsync());
            db.ChangeTracker.Clear();
            accessor.HttpContext = null;
            context.SetStore(Guid.Empty, "default");
            var lifecycle = new DemoTrialLifecycleService(db, services.GetRequiredService<UserManager<AppUser>>(), builder.Configuration);
            Assert.That(await lifecycle.DeleteAsync(id, true, true, false, default), Is.True);
            db.ChangeTracker.Clear();
            Assert.That(await db.Set<Store>().AnyAsync(s => s.Id == trial.Id), Is.False);
            Assert.That(await db.Set<Store>().AnyAsync(s => s.Id == other.Id), Is.True);
            Assert.That(await db.Set<Store>().AnyAsync(s => s.Id == template.Id), Is.True);
            Assert.That(await db.Set<Customer>().IgnoreQueryFilters().AnyAsync(x => x.Id == outsider.Id), Is.True);
            Assert.That(await db.Set<Customer>().IgnoreQueryFilters().AnyAsync(x => x.Id == own.Id), Is.False);
            Assert.That(await db.Set<DemoRegistrationRecord>().AnyAsync(x => x.Id == id), Is.False);
        }
        finally { accessor.HttpContext = null; await db.Database.EnsureDeletedAsync(); }
    }
}
