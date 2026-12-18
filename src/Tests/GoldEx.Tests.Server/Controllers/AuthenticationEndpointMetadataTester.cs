using GoldEx.Sdk.Common;
using GoldEx.Server.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace GoldEx.Tests.Server.Controllers;

public class AuthenticationEndpointMetadataTester
{
    [Test]
    public async Task PublicEntryPointsDoNotExposeProtectedAccountAndLicenseOperations()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddControllers().AddApplicationPart(typeof(UserAccountsController).Assembly);
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        app.MapControllers();

        var endpoints = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .ToArray();

        AssertPublic(Find<LicensesController>(nameof(LicensesController.Callback)), "POST");
        AssertPublic(Find<UserAccountsController>(nameof(UserAccountsController.GetPasskeyRequestOptionsAsync)), "GET");

        foreach (var method in new[]
        {
            nameof(UserAccountsController.GetPasskeysAsync),
            nameof(UserAccountsController.GetPasskeyCreationOptionsAsync),
            nameof(UserAccountsController.AddPasskeyAsync),
            nameof(UserAccountsController.RemovePasskeyAsync)
        })
        {
            AssertOwnerOrAdmin(Find<UserAccountsController>(method));
        }

        AssertOwnerOrAdmin(Find<LicensesController>(nameof(LicensesController.RegisterAsync)));
        AssertOwnerOrAdmin(Find<LicensesController>(nameof(LicensesController.SendTokenAsync)));
        return;

        Microsoft.AspNetCore.Http.Endpoint Find<TController>(string method) =>
            endpoints.Single(endpoint =>
            {
                var action = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()!;
                return action.ControllerTypeInfo.AsType() == typeof(TController) && action.MethodInfo.Name == method;
            });
    }

    private static void AssertPublic(Microsoft.AspNetCore.Http.Endpoint endpoint, string verb)
    {
        Assert.That(endpoint.Metadata.GetMetadata<IAllowAnonymous>(), Is.Not.Null);
        Assert.That(endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods, Is.EqualTo(new[] { verb }));
        Assert.That(endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()!.MethodInfo
            .GetCustomAttributes(inherit: false).OfType<IAuthorizeData>(), Is.Empty);
    }

    private static void AssertOwnerOrAdmin(Microsoft.AspNetCore.Http.Endpoint endpoint)
    {
        Assert.That(endpoint.Metadata.GetMetadata<IAllowAnonymous>(), Is.Null);
        Assert.That(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data =>
            data.Roles?.Split(',', StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal)
                .SetEquals(new[] { BuiltinRoles.Administrators, BuiltinRoles.Owners }) == true), Is.True);
    }
}
