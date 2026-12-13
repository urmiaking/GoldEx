using System.Security.Claims;
using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.Authorization;
using GoldEx.Server.Common.Authorization;
using GoldEx.Server.Controllers;
using GoldEx.Shared.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace GoldEx.Tests.Server.Application.Services;

[TestFixture]
public class PaidStoreManagementPolicyTester
{
    [TestCase(BuiltinRoles.Administrators, "", true)]
    [TestCase(BuiltinRoles.Owners, "", true)]
    [TestCase(DemoAccess.Role, "", false)]
    [TestCase(BuiltinRoles.Owners, DemoAccess.StoreClaim, false)]
    [TestCase(BuiltinRoles.Administrators, DemoAccess.ExpiryClaim, false)]
    [TestCase(BuiltinRoles.Administrators, "role", false)]
    [TestCase("Employee", "", false)]
    [TestCase("", "", false)]
    public async Task PolicyEnforcesRolesAndAllDemoMarkers(string role, string marker, bool expected)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationCore();
        services.AddSingleton<IAuthorizationPolicyProvider, AuthorizationPolicyProvider>();
        services.AddSingleton<IApplicationPolicyProvider, PaidStoreManagementPolicy>();
        await using var provider = services.BuildServiceProvider();
        var claims = new List<Claim>();
        if (role.Length != 0) claims.Add(new Claim(ClaimTypes.Role, role));
        if (marker == "role") claims.Add(new Claim(ClaimTypes.Role, DemoAccess.Role));
        else if (marker.Length != 0) claims.Add(new Claim(marker, "marker"));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, role.Length == 0 ? null : "test"));
        var result = await provider.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(principal, null, PaidStoreManagementPolicy.Name);
        Assert.That(result.Succeeded, Is.EqualTo(expected));
    }

    [Test]
    public void PrivilegedApisUsePolicyWithoutDemoAllowlist()
    {
        foreach (var type in new[] { typeof(StoreBackupsController), typeof(StorePriceSettingsController) })
        {
            Assert.That(type.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>()
                .Any(a => a.Policy == PaidStoreManagementPolicy.Name), Is.True, type.Name);
            foreach (var method in type.GetMethods().Where(m => m.DeclaringType == type))
                Assert.That(method.GetCustomAttributes(typeof(DemoReadAttribute), true), Is.Empty, method.Name);
        }
        foreach (var name in new[] { "GetSettingsAsync", "GetProviderCatalogAsync", "ValidateProviderSymbolAsync", "UpdateStatusAsync", "SetPinnedAsync", "UpdateSettingAsync" })
        {
            var method = typeof(PriceController).GetMethod(name)!;
            Assert.That(method.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>()
                .Any(a => a.Policy == PaidStoreManagementPolicy.Name), Is.True, name);
            Assert.That(method.GetCustomAttributes(typeof(DemoReadAttribute), true), Is.Empty, name);
        }
        Assert.That(typeof(PriceController).GetMethod("GetHistoryAsync")!.GetCustomAttributes(typeof(DemoReadAttribute), true), Is.Not.Empty);
    }
}
