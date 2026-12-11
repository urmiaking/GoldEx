using GoldEx.Shared.Enums;

namespace GoldEx.Shared.DTOs.Reporting;

public record ProfitAnalysisRpResponse(
    List<ProfitAnalysisSummary> Summaries,
    List<ProfitAnalysisRow> Items,
    int TotalCount,
    int CalculatedCount,
    int IncompleteCount)
{
    public List<ProfitAnalysisRow> IncompleteItems { get; init; } = [];
    public int WeightedCount { get; init; }
    public decimal NetSalesWeight { get; init; }
    public decimal PurchaseCostWeight { get; init; }
    public decimal ProfitWeight => NetSalesWeight - PurchaseCostWeight;
    public decimal NewGoldProfitWeight { get; init; }
    public decimal UsedGoldProfitWeight { get; init; }
    public List<WeightedProfitTrendPoint> WeightedTrend { get; init; } = [];
}

public record WeightedProfitTrendPoint(DateOnly Date, decimal ProfitWeight, int CalculatedCount, int TotalCount);

public record ProfitAnalysisSummary(
    Guid PriceUnitId,
    string PriceUnit,
    int Count,
    decimal NetSales,
    decimal PurchaseCost,
    decimal GrossProfit,
    decimal GoldPriceEffect,
    decimal ExchangeRateEffect,
    decimal TradingMargin);

public record ProfitAnalysisRow(
    Guid InvoiceId,
    long InvoiceNumber,
    DateOnly InvoiceDate,
    string CustomerName,
    string ProductName,
    string Barcode,
    decimal WeightEquivalent,
    Guid? PurchaseInvoiceId,
    long? PurchaseInvoiceNumber,
    DateOnly? PurchaseDate,
    Guid PriceUnitId,
    string PriceUnit,
    decimal? NetSales,
    decimal? PurchaseCost,
    decimal? GrossProfit,
    decimal? GoldPriceEffect,
    decimal? ExchangeRateEffect,
    decimal? TradingMargin,
    string? IncompleteReason)
{
    public InvoiceType? PurchaseInvoiceType { get; init; }
    public bool IsUsedAcquisition { get; init; }
    public bool IsOpeningAcquisition { get; init; }
    public bool IsInstantAcquisition { get; init; }
    public decimal? WageWeight { get; init; }
    public decimal? SellerProfitWeight { get; init; }
    public decimal? NetSalesWeight { get; init; }
    public decimal? PurchaseCostWeight { get; init; }
    public decimal? ProfitWeight => NetSalesWeight - PurchaseCostWeight;
}