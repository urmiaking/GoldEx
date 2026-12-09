using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using GoldEx.Sdk.Common.Definitions;
using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Shared.Enums;

namespace GoldEx.Server.Infrastructure.Services.Price;

public sealed partial class TgjuMarketHistorySource(HttpClient client)
{
    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");
    private const string ProfileBase = "https://www.tgju.org/profile/";

    public static DateTime TehranTime(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Tehran).DateTime;

    public static string HistoryUrl(string symbol) => ProfileBase + Uri.EscapeDataString(symbol) + "/history";

    public static string? GetSymbol(PriceCatalog catalog) => catalog switch
    {
        PriceCatalog.Mazanne => "gold_futures",
        PriceCatalog.Geram18 => "geram18",
        PriceCatalog.Geram24 => "geram24",
        PriceCatalog.SekehYekGerami => "gerami",
        PriceCatalog.SekehYekGeramiBubble => "gerami_blubber",
        PriceCatalog.RobSeke => "rob",
        PriceCatalog.RobSekeBubble => "rob_blubber",
        PriceCatalog.NimSeke => "nim",
        PriceCatalog.NimSekeBubble => "nim_blubber",
        PriceCatalog.SekehEmami => "sekee",
        PriceCatalog.SekehEmamiBubble => "coin_blubber",
        PriceCatalog.SekehBaharAzadi => "sekeb",
        PriceCatalog.SekehBaharAzadiBubble => "sekeb_blubber",
        PriceCatalog.Sekeh100Sooti => "سکه-پارسیان-۰-۱۰۰",
        PriceCatalog.Sekeh200Sooti => "سکه-پارسیان-۰-۲۰۰",
        PriceCatalog.Sekeh300Sooti => "سکه-پارسیان-۰-۳۰۰",
        PriceCatalog.Sekeh400Sooti => "سکه-پارسیان-۰-۴۰۰",
        PriceCatalog.Sekeh500Sooti => "سکه-پارسیان-۰-۵۰۰",
        PriceCatalog.Sekeh600Sooti => "سکه-پارسیان-۰-۶۰۰",
        PriceCatalog.Sekeh700Sooti => "سکه-پارسیان-۰-۷۰۰",
        PriceCatalog.Sekeh800Sooti => "سکه-پارسیان-۰-۸۰۰",
        PriceCatalog.Sekeh900Sooti => "سکه-پارسیان-۰-۹۰۰",
        PriceCatalog.Sekeh1GeramiParsian => "سکه-پارسیان-۱-۰۰۰",
        PriceCatalog.Sekeh11GeramiParsian => "سکه-پارسیان-۱-۱۰۰",
        PriceCatalog.Sekeh12GeramiParsian => "سکه-پارسیان-۱-۲۰۰",
        PriceCatalog.Sekeh13GeramiParsian => "سکه-پارسیان-۱-۳۰۰",
        PriceCatalog.Sekeh14GeramiParsian => "سکه-پارسیان-۱-۴۰۰",
        PriceCatalog.Sekeh15GeramiParsian => "سکه-پارسیان-۱-۵۰۰",
        PriceCatalog.UsDollar => "price_dollar_rl",
        PriceCatalog.PriceGel => "price_gel",
        PriceCatalog.PriceAmd => "price_amd",
        PriceCatalog.PriceAzn => "price_azn",
        PriceCatalog.PriceThb => "price_thb",
        PriceCatalog.PriceAfn => "price_afn",
        PriceCatalog.PriceBhd => "price_bhd",
        PriceCatalog.PriceSek => "price_sek",
        PriceCatalog.PriceSyp => "price_syp",
        PriceCatalog.BankIqd => "bank_iqd",
        PriceCatalog.SwitzerlandFranc => "price_chf",
        PriceCatalog.TurkeyLira => "price_try",
        PriceCatalog.ChinaYuan => "price_cny",
        PriceCatalog.CanadaDollar => "price_cad",
        PriceCatalog.AustralianDollar => "price_aud",
        PriceCatalog.KuwaitiDinar => "price_kwd",
        PriceCatalog.Yen100 => "price_jpy",
        PriceCatalog.GbPound => "price_gbp",
        PriceCatalog.UaeDeram => "price_aed",
        PriceCatalog.PriceRub => "price_rub",
        PriceCatalog.PriceMyr => "price_myr",
        PriceCatalog.PriceOmr => "price_omr",
        PriceCatalog.PriceQar => "price_qar",
        PriceCatalog.PricePkr => "price_pkr",
        PriceCatalog.PriceInr => "price_inr",
        PriceCatalog.SaudiArabiaRiyal => "price_sar",
        PriceCatalog.Euro => "price_eur",
        PriceCatalog.Gold => "ons",
        PriceCatalog.Silver => "silver",
        PriceCatalog.Palladium => "palladium",
        PriceCatalog.Platinum => "platinum",
        PriceCatalog.GeramiSilver => "silver_999",
        _ => null
    };

    public async Task<IReadOnlyList<MarketPriceBar>> FetchAsync(PriceCatalog catalog, string symbol, bool intraday,
        DateTime now, CancellationToken cancellationToken)
    {
        var path = Uri.EscapeDataString(symbol);
        if (intraday)
        {
            // The today-table API gives times without dates. The same profile's chart embeds dated Unix ticks.
            var html = await client.GetStringAsync(ProfileBase + path + "/charts", cancellationToken);
            return ParseIntraday(html, catalog, now);
        }

        var url = $"https://api.tgju.org/v1/market/indicator/summary-table-data/{path}?start=0&length=400&lang=fa";
        var json = await client.GetStringAsync(url, cancellationToken);
        return ParseDaily(json, catalog, now.Date);
    }

    public static IReadOnlyList<MarketPriceBar> ParseDaily(string json, PriceCatalog catalog, DateTime today)
    {
        using var document = JsonDocument.Parse(json);
        var rows = document.RootElement.GetProperty("data");
        if (rows.ValueKind != JsonValueKind.Array)
            throw new JsonException("TGJU summary data must be an array.");

        var allowSigned = catalog.GetMarketType() == MarketType.BubbleCoin;
        var bars = new SortedDictionary<DateTime, MarketPriceBar>();
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() < 7 ||
                row[6].ValueKind != JsonValueKind.String ||
                !DateTime.TryParseExact(row[6].GetString(), "yyyy/MM/dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var day) || day > today || day < today.AddYears(-2) ||
                !TryAmount(row[0], allowSigned, out var open) || !TryAmount(row[1], allowSigned, out var low) ||
                !TryAmount(row[2], allowSigned, out var high) || !TryAmount(row[3], allowSigned, out var close) ||
                low > Math.Min(open, close) || high < Math.Max(open, close))
                continue;

            bars.TryAdd(day, new(catalog, false, day, open, high, low, close));
        }

        if (bars.Count == 0 && rows.GetArrayLength() != 0)
            throw new JsonException("TGJU returned no valid daily bars.");

        return bars.Values.ToArray();
    }

    public static IReadOnlyList<MarketPriceBar> ParseIntraday(string html, PriceCatalog catalog, DateTime now)
    {
        var match = IntradaySeries().Match(html);
        if (!match.Success)
            throw new FormatException("TGJU intraday chart series was not found.");

        using var document = JsonDocument.Parse(match.Groups[1].Value.TrimEnd(' ', '\t', ','));
        var rows = document.RootElement[0].GetProperty("data");
        if (rows.ValueKind == JsonValueKind.Null)
            return [];

        var allowSigned = catalog.GetMarketType() == MarketType.BubbleCoin;
        var ticks = new SortedDictionary<DateTime, decimal>();
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Array || row.GetArrayLength() < 2 ||
                row[0].ValueKind != JsonValueKind.Number || !row[0].TryGetInt64(out var epoch) ||
                epoch is < 0 or > 253_402_214_400_000 ||
                !TryAmount(row[1], allowSigned, out var amount))
                continue;

            var at = TehranTime(DateTimeOffset.FromUnixTimeMilliseconds(epoch));
            if (at <= now && at.Date >= now.Date.AddDays(-14))
                ticks[at] = amount;
        }

        return ticks.GroupBy(t => new DateTime(t.Key.Year, t.Key.Month, t.Key.Day, t.Key.Hour, t.Key.Minute / 5 * 5, 0))
            .Select(group => new MarketPriceBar(catalog, true, group.Key, group.First().Value,
                group.Max(t => t.Value), group.Min(t => t.Value), group.Last().Value))
            .ToArray();
    }

    private static bool TryAmount(JsonElement element, bool allowSigned, out decimal amount)
    {
        amount = 0;
        var parsed = element.ValueKind switch
        {
            JsonValueKind.Number => element.TryGetDecimal(out amount),
            JsonValueKind.String => decimal.TryParse(element.GetString()?.Replace(",", ""),
                NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out amount),
            _ => false
        };
        return parsed && (allowSigned || amount > 0) && amount is >= -10_000_000_000_000m and <= 10_000_000_000_000m;
    }

    [GeneratedRegex("""\bseries\s*:\s*(\[\s*\{\s*"name"\s*:\s*"امروز"[^\r\n]*)""")]
    private static partial Regex IntradaySeries();
}
