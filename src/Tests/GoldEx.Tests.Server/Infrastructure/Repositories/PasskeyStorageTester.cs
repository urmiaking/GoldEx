using GoldEx.Sdk.Server.Domain.Entities.Identity;
using GoldEx.Server.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace GoldEx.Tests.Server.Infrastructure.Repositories;

[TestFixture]
public class PasskeyStorageTester
{
    [Test]
    public void SqlServerIdentity_PreservesTheExistingPasskeyJsonColumnAndMigration()
    {
        var services = new ServiceCollection();
        services.Configure<IdentityOptions>(o => o.Stores.SchemaVersion = IdentitySchemaVersions.Version3);
        using var application = services.BuildServiceProvider();
        var options = new DbContextOptionsBuilder<GoldExDbContext>()
            .UseApplicationServiceProvider(application)
            .UseSqlServer(
                "Server=localhost;Database=GoldEx_PasskeyMetadataOnly;Integrated Security=true")
            .Options;

        using var context = new GoldExDbContext(options);
        var passkey = context.Model.FindEntityType(typeof(AppUserPasskey))!;

        Assert.That(passkey.GetTableName(), Is.EqualTo("UserPasskeys"));
        var json = passkey.FindNavigation(nameof(AppUserPasskey.Data))!;
        Assert.That(json.TargetEntityType.GetContainerColumnName(), Is.EqualTo("Data"));
        var dataColumn = context.Model.GetRelationalModel().Tables.Single(table => table.Name == "UserPasskeys")
            .FindColumn("Data");
        Assert.That(dataColumn!.StoreType, Is.EqualTo("nvarchar(max)"));

        var migrations = context.GetService<IMigrationsAssembly>();
        var metadataOnly = migrations.Migrations["20261218182704_UpgradeToEfCore11"];
        var migration = migrations.CreateMigration(metadataOnly, context.Database.ProviderName!);
        Assert.That(migration.UpOperations, Is.Empty, "An already-applied migration must remain a no-op.");
        Assert.That(migration.DownOperations, Is.Empty);
        Assert.That(context.Database.HasPendingModelChanges(), Is.False,
            "The deployed migrations must fully describe the new EF model.");
    }
}
