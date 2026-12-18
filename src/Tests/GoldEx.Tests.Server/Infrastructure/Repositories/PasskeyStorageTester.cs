using GoldEx.Sdk.Server.Domain.Entities.Identity;
using GoldEx.Server.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace GoldEx.Tests.Server.Infrastructure.Repositories;

[TestFixture]
public class PasskeyStorageTester
{
    [Test]
    public void SqlServerIdentityUpgrade_PreservesTheExistingPasskeyJsonColumn()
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
        Assert.That(passkey.FindNavigation(nameof(AppUserPasskey.Data)), Is.Null);
        var json = passkey.FindComplexProperty(nameof(AppUserPasskey.Data))!;
        Assert.That(json.ComplexType.GetContainerColumnName(), Is.EqualTo("Data"));
        Assert.That(context.Database.HasPendingModelChanges(), Is.False,
            "The deployed migrations must fully describe the new EF model.");
    }
}
