using System.Text;
using GoldEx.Server.Domain.PriceAggregate;
using GoldEx.Shared.Enums;

namespace GoldEx.Server.Application.Services.PriceProviders;

internal static class PriceInstrumentPolicy
{
    // Provider labels differ slightly; only reviewed aliases are equivalent to an accounting instrument.
    public static bool Matches(Price price, string providerTitle)
    {
        var title = Normalize(providerTitle);
        if (title == Normalize(price.Title)) return true;
        var aliases = price.PriceCatalog switch
        {
            PriceCatalog.Geram18 => new[] { "طلای 18 عیار", "طلا 18 عیار", "گرم طلای 18 عیار", "طلای 18 عیار / 750", "طلا 18 عیار / 750", "طلای 18 عیار 750", "هر گرم طلای 18 عیار" },
            PriceCatalog.Geram24 => new[] { "طلای 24 عیار", "طلا 24 عیار", "گرم طلای 24 عیار", "طلای 24 عیار / 999", "طلا 24 عیار / 999" },
            PriceCatalog.Mazanne => new[] { "آب شده نقدی", "طلای آبشده نقدی", "مثقال طلای آبشده نقدی", "مظنه", "مثقال طلای 17 عیار" },
            PriceCatalog.UsDollar => new[] { "دلار آمریکا", "دلار آزاد", "دلار بازار آزاد", "دلار آمریکا (آزاد)" },
            PriceCatalog.SekehEmami => new[] { "سکه امامی (طرح جدید)", "سکه طرح جدید", "سکه تمام امامی" },
            PriceCatalog.SekehBaharAzadi => new[] { "سکه بهار آزادی (طرح قدیم)", "سکه طرح قدیم", "تمام سکه بهار آزادی" },
            PriceCatalog.SekehYekGerami => new[] { "سکه گرمی", "سکه یک گرمی" },
            PriceCatalog.Gold => new[] { "اونس جهانی طلا", "انس طلا", "اونس طلا", "انس جهانی طلا" },
            _ => Array.Empty<string>()
        };
        return aliases.Any(a => Normalize(a) == title);
    }

    private static string Normalize(string value)
    {
        var result = new StringBuilder();
        var chars = value.Trim().Normalize(NormalizationForm.FormKC);
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if ((c is '.' or ',' or '٫') && i > 0 && i + 1 < chars.Length && char.IsDigit(chars[i - 1]) && char.IsDigit(chars[i + 1]))
            {
                result.Append('.');
                continue;
            }
            var ch = c switch
            {
                'ي' or 'ى' => 'ی',
                'ك' => 'ک',
                >= '۰' and <= '۹' => (char)('0' + c - '۰'),
                >= '٠' and <= '٩' => (char)('0' + c - '٠'),
                _ => c
            };
            if (char.IsLetterOrDigit(ch)) result.Append(char.ToUpperInvariant(ch));
        }
        return result.ToString();
    }
}
