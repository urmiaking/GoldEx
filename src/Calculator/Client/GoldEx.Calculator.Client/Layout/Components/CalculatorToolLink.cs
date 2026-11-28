using GoldEx.Calculator.Shared.Routings;
using Microsoft.AspNetCore.Components.Routing;

namespace GoldEx.Calculator.Client.Layout.Components;

public sealed class CalculatorToolLink : NavLink
{
    protected override bool ShouldMatch(string currentUriAbsolute) =>
        base.ShouldMatch(currentUriAbsolute) ||
        (AdditionalAttributes?.TryGetValue("href", out var href) is true &&
         href is ClientRoutes.Home.Index &&
         new Uri(currentUriAbsolute).AbsolutePath.TrimEnd('/').Equals(ClientRoutes.Calculator.Simple, StringComparison.OrdinalIgnoreCase));
}
