namespace GoldEx.Shared.DTOs.Prices;

public sealed record MarketPricePoint(DateTime At, decimal Open, decimal High, decimal Low, decimal Close);

public sealed record MarketPriceHistoryResponse(
    string Title,
    string Unit,
    string? SourceUrl,
    bool ProviderUnavailable,
    DateOnly MarketDate,
    IReadOnlyList<MarketPricePoint> Points);
