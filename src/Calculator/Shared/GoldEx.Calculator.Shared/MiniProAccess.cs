using System.Security.Claims;
using GoldEx.Sdk.Common;

namespace GoldEx.Calculator.Shared;

public static class MiniProAccess
{
    public const string Roles = BuiltinRoles.Karats + "," + BuiltinRoles.Administrators;
    public const string PurchaseUrl = "https://goldexsoft.ir/";
    public static bool HasAccess(ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true &&
        (user.IsInRole(BuiltinRoles.Karats) || user.IsInRole(BuiltinRoles.Administrators));

    public static bool HasEligibleRole(IEnumerable<string> roles) =>
        roles.Any(role => string.Equals(role, BuiltinRoles.Karats, StringComparison.OrdinalIgnoreCase)
                       || string.Equals(role, BuiltinRoles.Administrators, StringComparison.OrdinalIgnoreCase));

    public static string LoginUrl(string returnUrl) =>
        "/Account/Login?returnUrl=" + Uri.EscapeDataString(returnUrl);
}
