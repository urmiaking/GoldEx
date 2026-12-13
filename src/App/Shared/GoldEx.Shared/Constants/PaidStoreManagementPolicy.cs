using GoldEx.Sdk.Common;
using GoldEx.Sdk.Common.Authorization;
using Microsoft.AspNetCore.Authorization;

namespace GoldEx.Shared.Constants;

/// <summary>Privileged settings are never available to demo accounts.</summary>
public sealed class PaidStoreManagementPolicy : IApplicationPolicyProvider
{
    public const string Name = "PaidStoreManagement";
    public string Category => "Store management";

    public IEnumerable<PolicyDefinition> GetPolicies() =>
    [
        PolicyDefinition.Build(Name, "Non-demo store administration", builder => builder
            .RequireAuthenticatedUser()
            .RequireRole(BuiltinRoles.Administrators, BuiltinRoles.Owners)
            .RequireAssertion(context => !DemoAccess.IsDemo(context.User)))
    ];
}