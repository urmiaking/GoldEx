using GoldEx.Calculator.Shared.Routings;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Calculator.Client.Layout.Components;

public sealed record MiniDestination(string Href, string Label, string Icon, bool IsPro = false);

public static class MiniNavigation
{
    public const string IconPath = "/icons/touch/apple-touch-icon-180x180.png";

    public static readonly MiniDestination Gold = new(ClientRoutes.Home.Index, "طلا و جواهر", "calculator");
    public static readonly MiniDestination TradeIn = new(ClientRoutes.Calculator.TradeIn, "تعویض طلا", "transfer", true);
    public static readonly MiniDestination CoinBubble = new(ClientRoutes.Calculator.CoinBubble, "حباب سکه", "coin", true);
    public static readonly MiniDestination Assay = new(ClientRoutes.Calculator.Assay, "عیارسنجی و ۷۵۰", "scale", true);
    public static readonly MiniDestination Dca = new(ClientRoutes.Calculator.Dca, "میانگین خرید", "chart-bar", true);
    public static readonly MiniDestination Reverse = new(ClientRoutes.Calculator.Reverse, "ارز به طلا", "gem", true);
    public static readonly MiniDestination Currency = new(ClientRoutes.Calculator.Currency, "تبدیل ارز", "wallet");
    public static readonly MiniDestination Invoices = new(ClientRoutes.Invoices.Index, "فاکتورها", "file", true);
    public static readonly MiniDestination About = new(ClientRoutes.About.Index, "درباره ما", "info");

    public static IReadOnlyList<MiniDestination> Tools { get; } = [Gold, TradeIn, CoinBubble, Assay, Dca, Reverse, Currency];

    public static MiniDestination GetCurrent(NavigationManager navigation)
    {
        var path = new Uri(navigation.Uri).AbsolutePath.TrimEnd('/');
        if (path.Equals(About.Href, StringComparison.OrdinalIgnoreCase)) return About;
        if (path.Equals(Invoices.Href, StringComparison.OrdinalIgnoreCase)) return Invoices;
        return Tools.FirstOrDefault(tool => path.Equals(tool.Href, StringComparison.OrdinalIgnoreCase)) ?? Gold;
    }
}
