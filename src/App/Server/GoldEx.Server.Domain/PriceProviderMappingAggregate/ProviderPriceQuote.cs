using GoldEx.Sdk.Common.Definitions;
using GoldEx.Shared.Enums;

namespace GoldEx.Server.Domain.PriceProviderMappingAggregate;

/// <summary>Latest validated provider quote, shared across stores choosing the same symbol.</summary>
public sealed class ProviderPriceQuote
{
    private ProviderPriceQuote() { }

    public PriceProviderType ProviderType { get; private set; }
    public string NormalizedSymbol { get; private set; } = string.Empty;
    public MarketType MarketType { get; private set; }
    public decimal CurrentValue { get; private set; }
    public DateTime LastUpdate { get; private set; }
    public string Unit { get; private set; } = string.Empty;
    public string DailyChangeRate { get; private set; } = string.Empty;

    public static ProviderPriceQuote Create(PriceProviderType providerType, string symbol,
        MarketType marketType, decimal currentValue, DateTime lastUpdate, string unit, string dailyChangeRate)
    {
        ValidateProvider(providerType);
        var quote = new ProviderPriceQuote
        {
            ProviderType = providerType,
            NormalizedSymbol = NormalizeSymbol(symbol),
            MarketType = marketType
        };
        quote.TryUpdate(currentValue, lastUpdate, unit, dailyChangeRate);
        return quote;
    }

    public bool TryUpdate(decimal currentValue, DateTime lastUpdate, string unit, string dailyChangeRate)
    {
        if (currentValue <= 0 && MarketType != MarketType.BubbleCoin) throw new ArgumentOutOfRangeException(nameof(currentValue));
        if (lastUpdate == default) throw new ArgumentOutOfRangeException(nameof(lastUpdate));
        ArgumentException.ThrowIfNullOrWhiteSpace(unit);
        ArgumentNullException.ThrowIfNull(dailyChangeRate);
        if (unit.Length > 50 || dailyChangeRate.Length > 50) throw new ArgumentException("Invalid quote metadata.");
        if (LastUpdate != default && lastUpdate < LastUpdate) return false;
        if (LastUpdate == lastUpdate && CurrentValue == currentValue && Unit == unit && DailyChangeRate == dailyChangeRate)
            return false;
        CurrentValue = currentValue;
        LastUpdate = lastUpdate;
        Unit = unit;
        DailyChangeRate = dailyChangeRate;
        return true;
    }

    public static string NormalizeSymbol(string symbol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        var normalized = symbol.Trim().ToUpperInvariant();
        if (normalized.Length > 150) throw new ArgumentException("Provider symbol is too long.", nameof(symbol));
        return normalized;
    }

    public static void ValidateProvider(PriceProviderType providerType)
    {
        if (!Enum.IsDefined(providerType) || providerType == PriceProviderType.Manual)
            throw new ArgumentOutOfRangeException(nameof(providerType));
    }
}
