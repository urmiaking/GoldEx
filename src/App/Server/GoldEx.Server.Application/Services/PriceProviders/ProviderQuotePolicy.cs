using GoldEx.Sdk.Common.Definitions;
using GoldEx.Server.Domain.PriceProviderMappingAggregate;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;

namespace GoldEx.Server.Application.Services.PriceProviders;

internal static class ProviderQuotePolicy
{
    public static ProviderPriceQuote? Create(PriceProviderType provider, string symbol,
        MarketType expectedMarket, IEnumerable<PriceResponse> ticks)
    {
        if (string.IsNullOrWhiteSpace(symbol) || symbol.Trim().Length > 150 ||
            provider == PriceProviderType.Manual || !Enum.IsDefined(provider)) return null;
        var matches = ticks.Where(x => string.Equals(x.Title?.Trim(), symbol.Trim(),
            StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count != 1) return null;
        var tick = matches[0];
        if (tick.MarketType != expectedMarket || (tick.CurrentValue <= 0 && expectedMarket != MarketType.BubbleCoin) ||
            tick.LastUpdate == default || tick.Change is null || tick.Change.Length > 50) return null;

        var unit = tick.Unit?.Trim();
        var value = tick.CurrentValue;
        var change = tick.Change;
        if (expectedMarket == MarketType.Ounce)
        {
            // The existing TGJU mapper reports xau in USD but labels it IRR.
            // Other providers must explicitly supply USD; BrsApi's gold mapper multiplies by ten.
            if (provider == PriceProviderType.BrsApi ||
                (provider != PriceProviderType.Tjgu && unit is not ("USD" or "دلار" or "دلار آمریکا")))
                return null;
            unit = "دلار آمریکا";
        }
        else
        {
            // Existing provider mappers already normalize domestic quotes to rials;
            // Signal may explicitly supply tomans. Reject unknown units rather than guessing.
            if (unit is "TMN" or "تومان")
            {
                if (value > decimal.MaxValue / 10m || value < decimal.MinValue / 10m) return null;
                value *= 10m;
                // Do not display a mismatched absolute daily change; retain percentage if supplied.
                var suffix = change.IndexOf('(');
                change = suffix >= 0 ? change[suffix..] : string.Empty;
            }
            else if (unit is not ("IRR" or "ریال" or "﷼")) return null;
            unit = "ریال";
        }
        if (value >= 100000000000000000000000000m || value <= -100000000000000000000000000m) return null;
        return ProviderPriceQuote.Create(provider, symbol, expectedMarket, value, tick.LastUpdate, unit!, change);
    }
}
